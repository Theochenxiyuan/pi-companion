using System.ComponentModel;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using PiCompanion.Application.Demo;
using PiCompanion.Application.PiRpc;
using PiCompanion.Application.Settings;
using PiCompanion.Application.Skills;
using PiCompanion.Core.Activation;
using PiCompanion.Core.Runs;
using PiCompanion.Core.Tasks;
using PiCompanion.Desktop.Branding;
using PiCompanion.Desktop.Design;
using PiCompanion.Desktop.Shell;
using PiCompanion.Desktop.Localization;
using PiCompanion.Desktop.Skills;

namespace PiCompanion.Desktop.PromptComposer;

public partial class PromptComposerWindow : Window
{
    private const double DefaultMinWidth = 540;
    private const double DefaultMinHeight = 480;
    private const double AttachmentChipWidth = 164;
    private const double AttachmentChipGap = 8;
    private const double AttachmentOverflowWidth = 44;
    private readonly TaskCoordinator _coordinator;
    private readonly AppSettingsService _settings;
    private readonly PiConfigurationService _piConfiguration;
    private readonly PiProjectTrustService _piProjectTrust = new();
    private readonly Action<ComposerDraft> _openChat;
    private readonly Action _showMonitor;
    private readonly SkillCompletionController _skillCompletion;
    private readonly ObservableCollection<ModelChoice> _modelChoices = [];
    private readonly ObservableCollection<PromptTemplateChoice> _taskTemplateChoices = [];
    private readonly ICollectionView _modelView;
    private readonly ICollectionView _taskTemplateView;
    private bool _modelSearchActive;
    private bool _modelSearchCancelled;
    private bool _allowModelSearchFocusExit;
    private bool _isPiConfigurationLoading;
    private bool _suppressPermissionSelectionChanged;
    private string _previousPermissionMode = "standard";
    private string? _modelSelectionBeforeSearch;
    private ComposerDraft? _pendingWorkspaceTrustDraft;
    private bool _isStartPending;
    private CancellationTokenSource? _prewarmCancellation;
    private PiConfigurationSnapshot _piSnapshot = PiConfigurationSnapshot.Unavailable(
        DesktopLocalizer.Text("尚未读取 Pi 配置。", "Pi configuration has not been loaded."));

    public ObservableCollection<ComposerAttachment> Attachments { get; } = [];
    public ObservableCollection<ComposerAttachment> VisibleAttachments { get; } = [];

    internal PromptComposerWindow(
        TaskCoordinator coordinator,
        AppSettingsService settings,
        PiConfigurationService piConfiguration,
        SkillCompletionProvider skillCompletion,
        Action<ComposerDraft> openChat,
        Action showMonitor)
    {
        InitializeComponent();
        PiAppIcon.ApplyTo(this);
        ModelComboBox.ItemsSource = _modelChoices;
        _modelView = CollectionViewSource.GetDefaultView(_modelChoices);
        _modelView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(ModelChoice.ProviderName)));
        _taskTemplateView = CollectionViewSource.GetDefaultView(_taskTemplateChoices);
        _taskTemplateView.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PromptTemplateChoice.GroupName)));
        TaskTemplateList.ItemsSource = _taskTemplateView;
        _coordinator = coordinator;
        _settings = settings;
        _piConfiguration = piConfiguration;
        _openChat = openChat;
        _showMonitor = showMonitor;
        _skillCompletion = new SkillCompletionController(
            PromptTextBox,
            SkillSuggestionPopup,
            SkillSuggestionList,
            SkillSuggestionStatus,
            cancellationToken => skillCompletion.GetEffectiveSkillsAsync(
                WorkingDirectoryText.Text,
                PiCompanion.Core.Tasks.TaskScopeKind.Workspace,
                cancellationToken: cancellationToken));
        WorkingDirectoryText.Text = Environment.CurrentDirectory;
        ThinkingComboBox.SelectionChanged += OnPrewarmInputChanged;
        AttachmentItems.ItemsSource = VisibleAttachments;
        AllAttachmentItems.ItemsSource = Attachments;
        DesktopMotionPreferences.Instance.EffectiveAnimationsChanged += OnEffectiveAnimationsChanged;
        DesktopLocalizer.Apply(this);
    }

    internal void RefreshTheme(AppTheme theme) => PiAppIcon.RefreshTheme(this, theme);

    public void RefreshLocalization()
    {
        var thinkingLevel = GetComboBoxValue(ThinkingComboBox);
        DesktopLocalizer.Apply(this);
        RefreshTaskTemplates();
        UpdateThinkingOptions(thinkingLevel);
        UpdateAttachmentState();
        UpdatePiSelectionState();
    }

    public bool AllowClose { get; set; }

    public async void ShowNearCursor()
    {
        PrepareForShow(Environment.CurrentDirectory, []);
        ShowPlaceAndFocus(() => WindowPlacementService.PlaceNearCursor(this));
        SchedulePrewarm();
        await RefreshPiDefaultsAsync();
        SchedulePrewarm();
    }

    public async void ShowActivation(ExplorerActivationRequest request)
    {
        var activation = ExplorerActivationValidator.Normalize(request);
        PrepareForShow(activation.WorkingDirectory, activation.SelectedPaths);
        ShowPlaceAndFocus(() => WindowPlacementService.PlaceNearActivation(
            this,
            activation.CursorPosition,
            activation.ExplorerWindowHandle));
        SchedulePrewarm();
        await RefreshPiDefaultsAsync();
        SchedulePrewarm();
    }

    private void PrepareForShow(string workingDirectory, IReadOnlyList<string> selectedPaths)
    {
        _skillCompletion.Invalidate();
        _pendingWorkspaceTrustDraft = null;
        WorkspaceTrustConfirmationOverlay.Visibility = Visibility.Collapsed;
        FullAccessConfirmationOverlay.Visibility = Visibility.Collapsed;
        WorkingDirectoryText.Text = workingDirectory;
        PromptTextBox.Text = string.Empty;
        Attachments.Clear();
        foreach (var selectedPath in selectedPaths)
        {
            Attachments.Add(CreateAttachment(selectedPath));
        }

        RefreshTaskTemplates();
        UpdateAttachmentState();
        SetValidationMessage(string.Empty);
        var initialSnapshot = _piConfiguration.CachedSnapshot ?? _piSnapshot;
        _isPiConfigurationLoading = initialSnapshot.Models.Count == 0;
        ApplyPiSnapshot(initialSnapshot, preserveSelection: false);
        SelectDefaultPermissionMode(_settings.Current.Tasks.PermissionMode);
    }

    private void ShowPlaceAndFocus(Action placeWindow)
    {
        AttachmentOverflowPopup.IsOpen = false;
        MinWidth = DefaultMinWidth;
        MinHeight = DefaultMinHeight;
        if (!IsVisible)
        {
            Show();
        }

        placeWindow();
        FocusPromptInput();
        _ = Dispatcher.BeginInvoke(
            DispatcherPriority.Input,
            new Action(FocusPromptInput));
    }

    private void FocusPromptInput()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle != IntPtr.Zero)
        {
            _ = SetForegroundWindow(handle);
        }

        _ = Activate();
        if (!IsActive)
        {
            return;
        }

        _ = Keyboard.Focus(PromptTextBox);
        PromptTextBox.Focus();
        PromptTextBox.CaretIndex = PromptTextBox.Text.Length;
    }

    private async void OnStartClick(object sender, RoutedEventArgs e)
    {
        if (_isStartPending)
        {
            return;
        }

        if (_skillCompletion.CommitSelection())
        {
            return;
        }

        var draft = CreateDraft();
        if (!ValidateDraft(draft, requirePrompt: true))
        {
            return;
        }

        SetStartPending(true);
        try
        {
            var trust = await Task.Run(() => _piProjectTrust.GetStatus(draft.WorkingDirectory));
            if (string.Equals(trust.Status, "undecided", StringComparison.Ordinal))
            {
                _pendingWorkspaceTrustDraft = draft;
                WorkspaceTrustPathText.Text = trust.WorkspacePath;
                WorkspaceTrustConfirmationOverlay.Visibility = Visibility.Visible;
                WorkspaceTrustAcceptButton.Focus();
                return;
            }

            await StartDraftAsync(draft);
        }
        catch (InvalidOperationException exception)
        {
            SetValidationMessage(DesktopLocalizer.Text(exception.Message));
        }
        finally
        {
            SetStartPending(false);
        }
    }

    private async Task StartDraftAsync(ComposerDraft draft)
    {
        if (_coordinator.Current is { Status: var status } && !status.IsActive())
        {
            _coordinator.BeginNewTask();
        }

        await _coordinator.StartAsync(
            draft.Prompt,
            draft.WorkingDirectory,
            draft.Model,
            draft.ThinkingLevel,
            DemoRunMode.InteractiveSuccess,
            attachments: draft.Attachments.Select(attachment => attachment.Path).ToArray(),
            permissionMode: draft.PermissionMode);
        PromptTextBox.Text = string.Empty;
        Hide();
        _showMonitor();
    }

    private async void OnWorkspaceTrustDecisionClick(object sender, RoutedEventArgs e)
    {
        if (_pendingWorkspaceTrustDraft is not { } draft ||
            sender is not FrameworkElement { Tag: string decision } ||
            _isStartPending)
        {
            return;
        }

        var trusted = string.Equals(decision, "trusted", StringComparison.Ordinal);
        SetStartPending(true);
        try
        {
            await Task.Run(() => _piProjectTrust.SetDecision(draft.WorkingDirectory, trusted));
            _pendingWorkspaceTrustDraft = null;
            WorkspaceTrustConfirmationOverlay.Visibility = Visibility.Collapsed;
            await StartDraftAsync(draft);
        }
        catch (InvalidOperationException exception)
        {
            SetValidationMessage(DesktopLocalizer.Text(exception.Message));
        }
        finally
        {
            SetStartPending(false);
        }
    }

    private void OnCancelWorkspaceTrustClick(object sender, RoutedEventArgs e) =>
        DismissWorkspaceTrustConfirmation();

    private void DismissWorkspaceTrustConfirmation()
    {
        if (_isStartPending)
        {
            return;
        }

        _pendingWorkspaceTrustDraft = null;
        WorkspaceTrustConfirmationOverlay.Visibility = Visibility.Collapsed;
        FocusPromptInput();
    }

    private void SetStartPending(bool pending)
    {
        _isStartPending = pending;
        StartTaskButton.IsEnabled = !pending;
        StartTaskButton.Content = pending
            ? DesktopLocalizer.Text("正在启动…", "Starting…")
            : DesktopLocalizer.Text("开始任务  Ctrl+Enter", "Start task  Ctrl+Enter");
        StartPendingIndicator.Visibility = pending ? Visibility.Visible : Visibility.Collapsed;
        WorkspaceTrustCancelButton.IsEnabled = !pending;
        WorkspaceTrustDeclineButton.IsEnabled = !pending;
        WorkspaceTrustAcceptButton.IsEnabled = !pending;
        UpdateStartPendingAnimation(pending);
        if (pending)
        {
            AutomationAnnouncement.NotifyLiveRegion(StartPendingText);
        }
    }

    private void OnEffectiveAnimationsChanged(object? sender, EventArgs e) =>
        UpdateStartPendingAnimation(_isStartPending);

    private void UpdateStartPendingAnimation(bool pending)
    {
        StartPendingSpinnerRotate.BeginAnimation(RotateTransform.AngleProperty, null);
        StartPendingSpinnerRotate.Angle = 0;
        if (!pending || !DesktopMotionPreferences.Instance.AnimationsEnabled)
        {
            return;
        }

        StartPendingSpinnerRotate.BeginAnimation(
            RotateTransform.AngleProperty,
            new DoubleAnimation(0, 360, GeneratedDesignTokens.MotionSpin)
            {
                RepeatBehavior = RepeatBehavior.Forever,
            },
            HandoffBehavior.SnapshotAndReplace);
    }

    private void OnOpenChatClick(object sender, RoutedEventArgs e)
    {
        if (_skillCompletion.CommitSelection())
        {
            return;
        }

        var draft = CreateDraft();
        if (!ValidateDraft(draft, requirePrompt: false))
        {
            return;
        }

        if (_coordinator.Current is { Status: var status } && !status.IsActive())
        {
            _coordinator.BeginNewTask();
        }

        PromptTextBox.Text = string.Empty;
        Hide();
        _openChat(draft);
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        CancelPendingPrewarm();
        AttachmentOverflowPopup.IsOpen = false;
        _skillCompletion.Close();
        Hide();
    }

    private void OnAttachmentOverflowClick(object sender, RoutedEventArgs e)
    {
        AttachmentOverflowPopup.IsOpen = !AttachmentOverflowPopup.IsOpen;
    }

    private void OnRemoveAttachmentClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: string path })
        {
            return;
        }

        var attachment = Attachments.FirstOrDefault(
            item => string.Equals(item.Path, path, StringComparison.OrdinalIgnoreCase));
        if (attachment is not null)
        {
            Attachments.Remove(attachment);
            UpdateAttachmentState();
        }
    }

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }

    private void OnResizeGripDragDelta(object sender, DragDeltaEventArgs e)
    {
        if (WindowState != WindowState.Normal)
        {
            return;
        }

        WindowPlacementService.ClampResizeToWorkArea(
            this,
            ActualWidth + e.HorizontalChange,
            ActualHeight + e.VerticalChange);
    }

    private void OnAttachmentHostSizeChanged(object sender, SizeChangedEventArgs e) => UpdateAttachmentState();

    private void OnTaskTemplateButtonClick(object sender, RoutedEventArgs e)
    {
        RefreshTaskTemplates();
        TaskTemplatePopup.IsOpen = !TaskTemplatePopup.IsOpen;
        if (!TaskTemplatePopup.IsOpen)
        {
            return;
        }

        TaskTemplateSearchBox.Clear();
        _taskTemplateView.Filter = null;
        _taskTemplateView.Refresh();
        TaskTemplateList.SelectedIndex = _taskTemplateView.IsEmpty ? -1 : 0;
        _ = Dispatcher.BeginInvoke(
            DispatcherPriority.Input,
            new Action(() =>
            {
                _ = Keyboard.Focus(TaskTemplateSearchBox);
                TaskTemplateSearchBox.CaretIndex = 0;
            }));
    }

    private void OnTaskTemplateSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_taskTemplateView is null)
        {
            return;
        }

        var query = TaskTemplateSearchBox.Text.Trim();
        _taskTemplateView.Filter = item => item is PromptTemplateChoice choice &&
            (query.Length == 0 ||
             choice.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             choice.Prompt.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             choice.TargetLabel.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             choice.GroupName.Contains(query, StringComparison.OrdinalIgnoreCase));
        _taskTemplateView.Refresh();
        TaskTemplateList.SelectedIndex = _taskTemplateView.IsEmpty ? -1 : 0;
    }

    private void OnTaskTemplateSearchPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Down && !_taskTemplateView.IsEmpty)
        {
            if (TaskTemplateList.SelectedIndex < 0)
            {
                TaskTemplateList.SelectedIndex = 0;
            }
            _ = Keyboard.Focus(TaskTemplateList);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && TaskTemplateList.SelectedItem is PromptTemplateChoice template)
        {
            ApplyTaskTemplate(template);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            TaskTemplatePopup.IsOpen = false;
            TaskTemplateButton.Focus();
            e.Handled = true;
        }
    }

    private void OnTaskTemplateListPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var item = ItemsControl.ContainerFromElement(TaskTemplateList, e.OriginalSource as DependencyObject) as ListBoxItem;
        if (item?.DataContext is PromptTemplateChoice template)
        {
            ApplyTaskTemplate(template);
            e.Handled = true;
        }
    }

    private void OnTaskTemplateListPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && TaskTemplateList.SelectedItem is PromptTemplateChoice template)
        {
            ApplyTaskTemplate(template);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            TaskTemplatePopup.IsOpen = false;
            TaskTemplateButton.Focus();
            e.Handled = true;
        }
    }

    private void RefreshTaskTemplates()
    {
        _taskTemplateChoices.Clear();
        var systemGroup = DesktopLocalizer.Text("系统模板", "System templates");
        var userGroup = DesktopLocalizer.Text("我的模板", "My templates");
        var anyWorkspace = DesktopLocalizer.Text("工作区（使用时选择）", "Workspace (choose when used)");

        _taskTemplateChoices.Add(new PromptTemplateChoice(
            systemGroup,
            DesktopLocalizer.Text("分析工程", "Analyze project"),
            DesktopLocalizer.Text("检查这个目录的工程结构并总结主要模块", "Inspect this directory structure and summarize the main modules"),
            anyWorkspace,
            null,
            null,
            "read-only"));
        _taskTemplateChoices.Add(new PromptTemplateChoice(
            systemGroup,
            DesktopLocalizer.Text("检查 TODO", "Review TODOs"),
            DesktopLocalizer.Text("查找这个工程中可能需要关注的 TODO 并给出摘要", "Find TODOs that may need attention in this project and summarize them"),
            anyWorkspace,
            null,
            null,
            "read-only"));
        _taskTemplateChoices.Add(new PromptTemplateChoice(
            systemGroup,
            DesktopLocalizer.Text("阅读文档", "Read documentation"),
            DesktopLocalizer.Text("阅读 README 和项目文档，概括当前实现状态", "Read the README and project documentation and summarize the current implementation"),
            anyWorkspace,
            null,
            null,
            "read-only"));

        var workingDirectory = NormalizePath(WorkingDirectoryText.Text);
        var workspaces = _coordinator.Workspaces;
        var currentWorkspace = workspaces.FirstOrDefault(workspace =>
            string.Equals(NormalizePath(workspace.WorkingDirectory), workingDirectory, StringComparison.OrdinalIgnoreCase));
        foreach (var template in _coordinator.TaskTemplates)
        {
            if (template.TargetKind == TaskTemplateTargetKind.GeneralChat ||
                template.WorkspaceId is { } workspaceId && currentWorkspace?.Id != workspaceId)
            {
                continue;
            }

            var targetLabel = template.TargetKind == TaskTemplateTargetKind.CurrentContext
                ? DesktopLocalizer.Text("不指定", "Not specified")
                : template.WorkspaceId is null
                    ? anyWorkspace
                    : currentWorkspace?.DisplayName ?? currentWorkspace?.Name ?? DesktopLocalizer.Text("当前工作区", "Current workspace");
            _taskTemplateChoices.Add(new PromptTemplateChoice(
                userGroup,
                template.IsPinned ? $"★ {template.Name}" : template.Name,
                template.Prompt,
                targetLabel,
                template.Model,
                template.ThinkingLevel,
                template.PermissionMode));
        }

        _taskTemplateView.Refresh();
    }

    private void ApplyTaskTemplate(PromptTemplateChoice template)
    {
        TaskTemplatePopup.IsOpen = false;
        SetValidationMessage(string.Empty);
        PromptTextBox.Text = template.Prompt;

        if (!string.IsNullOrWhiteSpace(template.Model) && !SelectComboBoxValue(ModelComboBox, template.Model))
        {
            SetValidationMessage(DesktopLocalizer.Text(
                "模板模型当前不可用，已保留现有模型。",
                "The template model is currently unavailable; the existing model was kept."));
        }

        if (!string.IsNullOrWhiteSpace(template.ThinkingLevel) &&
            !SelectComboBoxValue(ThinkingComboBox, template.ThinkingLevel))
        {
            SetValidationMessage(DesktopLocalizer.Text(
                "模板推理等级当前不可用，已使用模型的可用等级。",
                "The template reasoning level is currently unavailable; an available model level was used."));
        }

        if (!string.IsNullOrWhiteSpace(template.PermissionMode))
        {
            SelectDefaultPermissionMode(template.PermissionMode);
        }

        FocusPromptInput();
        SchedulePrewarm();
    }

    private static string NormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return path.Trim();
        }
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (WorkspaceTrustConfirmationOverlay.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.Escape)
            {
                DismissWorkspaceTrustConfirmation();
                e.Handled = true;
            }

            return;
        }

        if (_isStartPending)
        {
            e.Handled = true;
            return;
        }

        if (FullAccessConfirmationOverlay.Visibility == Visibility.Visible)
        {
            if (e.Key == Key.Escape)
            {
                DismissFullAccessConfirmation();
                e.Handled = true;
            }

            return;
        }

        if (e.Key == Key.Escape &&
            (ModelComboBox.IsDropDownOpen || ThinkingComboBox.IsDropDownOpen || PermissionComboBox.IsDropDownOpen))
        {
            if (ModelComboBox.IsDropDownOpen)
            {
                _modelSearchCancelled = true;
                _allowModelSearchFocusExit = true;
                ModelComboBox.IsDropDownOpen = false;
                ModelComboBox.Focus();
            }
            else if (ThinkingComboBox.IsDropDownOpen)
            {
                ThinkingComboBox.IsDropDownOpen = false;
                ThinkingComboBox.Focus();
            }
            else if (PermissionComboBox.IsDropDownOpen)
            {
                PermissionComboBox.IsDropDownOpen = false;
                PermissionComboBox.Focus();
            }

            e.Handled = true;
            return;
        }

        if (AttachmentOverflowPopup.IsOpen && e.Key == Key.Escape)
        {
            AttachmentOverflowPopup.IsOpen = false;
            AttachmentOverflowButton.Focus();
            e.Handled = true;
            return;
        }

        if (TaskTemplatePopup.IsOpen && e.Key == Key.Escape)
        {
            TaskTemplatePopup.IsOpen = false;
            TaskTemplateButton.Focus();
            e.Handled = true;
            return;
        }

        if (_skillCompletion.HandlePreviewKeyDown(e))
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            OnStartClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        CancelPendingPrewarm();
        _skillCompletion.Close();
        if (!AllowClose)
        {
            e.Cancel = true;
            Hide();
        }
        else
        {
            DesktopMotionPreferences.Instance.EffectiveAnimationsChanged -= OnEffectiveAnimationsChanged;
            _skillCompletion.Dispose();
        }
    }

    private ComposerDraft CreateDraft()
    {
        var model = GetComboBoxValue(ModelComboBox) ?? string.Empty;
        var thinking = (ThinkingComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "high";
        var permissionMode = (PermissionComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "standard";
        return new ComposerDraft(
            WorkingDirectoryText.Text,
            PromptTextBox.Text.Trim(),
            model,
            thinking,
            Attachments.ToArray(),
            permissionMode);
    }

    private void OnPermissionSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressPermissionSelectionChanged)
        {
            return;
        }

        var selected = GetComboBoxValue(PermissionComboBox) ?? "standard";
        if (!string.Equals(selected, "full-access", StringComparison.OrdinalIgnoreCase))
        {
            _previousPermissionMode = selected;
            UpdatePermissionVisualState(selected);
            return;
        }

        _suppressPermissionSelectionChanged = true;
        try
        {
            SelectComboBoxValue(PermissionComboBox, _previousPermissionMode);
            UpdatePermissionVisualState(_previousPermissionMode);
        }
        finally
        {
            _suppressPermissionSelectionChanged = false;
        }

        FullAccessConfirmationOverlay.Visibility = Visibility.Visible;
        _ = Keyboard.Focus(FullAccessCancelButton);
        FullAccessCancelButton.Focus();
        _ = Dispatcher.BeginInvoke(
            DispatcherPriority.Input,
            new Action(() =>
            {
                if (FullAccessConfirmationOverlay.Visibility == Visibility.Visible)
                {
                    _ = Keyboard.Focus(FullAccessCancelButton);
                    FullAccessCancelButton.Focus();
                }
            }));
    }

    private void OnCancelFullAccessClick(object sender, RoutedEventArgs e) =>
        DismissFullAccessConfirmation();

    private void OnConfirmFullAccessClick(object sender, RoutedEventArgs e)
    {
        _suppressPermissionSelectionChanged = true;
        try
        {
            SelectComboBoxValue(PermissionComboBox, "full-access");
            _previousPermissionMode = "full-access";
            UpdatePermissionVisualState("full-access");
        }
        finally
        {
            _suppressPermissionSelectionChanged = false;
        }

        DismissFullAccessConfirmation();
    }

    private void DismissFullAccessConfirmation()
    {
        FullAccessConfirmationOverlay.Visibility = Visibility.Collapsed;
        PermissionComboBox.Focus();
    }

    private void UpdatePermissionVisualState(string permissionMode)
    {
        var fullAccess = string.Equals(permissionMode, "full-access", StringComparison.OrdinalIgnoreCase);
        PermissionComboBox.SetResourceReference(
            ForegroundProperty,
            fullAccess ? "DangerBrush" : "TextPrimaryBrush");
        PermissionComboBox.SetResourceReference(
            BorderBrushProperty,
            fullAccess ? "DangerBrush" : "StrokeBrush");
    }

    private bool ValidateDraft(ComposerDraft draft, bool requirePrompt)
    {
        if (string.IsNullOrWhiteSpace(draft.Model))
        {
            SetValidationMessage(_piSnapshot.Error ?? DesktopLocalizer.Text("Pi 没有可用的默认模型", "Pi has no available default model"));
            return false;
        }

        if (!Directory.Exists(draft.WorkingDirectory))
        {
            SetValidationMessage(DesktopLocalizer.Text("工作目录不存在", "Working directory does not exist"));
            return false;
        }

        var unavailableAttachment = draft.Attachments.FirstOrDefault(
            attachment => !File.Exists(attachment.Path) && !Directory.Exists(attachment.Path));
        if (unavailableAttachment is not null)
        {
            SetValidationMessage(DesktopLocalizer.Text($"附件不可用：{unavailableAttachment.DisplayName}", $"Attachment unavailable: {unavailableAttachment.DisplayName}"));
            return false;
        }

        if (requirePrompt && string.IsNullOrWhiteSpace(draft.Prompt))
        {
            SetValidationMessage(DesktopLocalizer.Text("请输入任务内容", "Enter a task description"));
            return false;
        }

        SetValidationMessage(string.Empty);
        return true;
    }

    private void SetValidationMessage(string message)
    {
        ValidationText.Text = message;
        if (!string.IsNullOrWhiteSpace(message))
        {
            AutomationAnnouncement.NotifyLiveRegion(ValidationText);
        }
    }

    private void UpdateAttachmentState()
    {
        var hasAttachments = Attachments.Count > 0;
        EmptyAttachmentText.Visibility = hasAttachments ? Visibility.Collapsed : Visibility.Visible;
        AttachmentContentPanel.Visibility = hasAttachments ? Visibility.Visible : Visibility.Collapsed;

        VisibleAttachments.Clear();
        AttachmentOverflowCountText.Text = Attachments.Count.ToString(DesktopLocalizer.Culture);
        if (!hasAttachments)
        {
            AttachmentOverflowButton.Visibility = Visibility.Collapsed;
            AttachmentOverflowButton.ToolTip = null;
            AttachmentOverflowPopup.IsOpen = false;
            return;
        }

        var availableWidth = AttachmentContentHost.ActualWidth;
        if (availableWidth <= 0 || double.IsNaN(availableWidth))
        {
            availableWidth = Math.Max(AttachmentChipWidth, Width - 88);
        }

        var fullRowCapacity = CalculateAttachmentCapacity(availableWidth);
        var hasOverflow = Attachments.Count > fullRowCapacity;
        var visibleCount = hasOverflow
            ? CalculateAttachmentCapacityWithOverflow(availableWidth)
            : Attachments.Count;

        foreach (var attachment in Attachments.Take(Math.Min(Attachments.Count, visibleCount)))
        {
            VisibleAttachments.Add(attachment);
        }

        var hiddenAttachments = Attachments.Skip(visibleCount).ToArray();
        AttachmentOverflowButton.Visibility = hasOverflow ? Visibility.Visible : Visibility.Collapsed;
        AttachmentOverflowButton.Content = $"+{hiddenAttachments.Length}";
        if (!hasOverflow)
        {
            AttachmentOverflowPopup.IsOpen = false;
        }

        AttachmentOverflowButton.ToolTip = hasOverflow
            ? new TextBlock
            {
                Text = DesktopLocalizer.Text(
                        $"还有 {hiddenAttachments.Length} 个附件（点击查看或移除）",
                        hiddenAttachments.Length == 1
                            ? "1 more attachment (click to view or remove)"
                            : $"{hiddenAttachments.Length} more attachments (click to view or remove)") +
                    Environment.NewLine + string.Join(Environment.NewLine, hiddenAttachments.Select(attachment => attachment.Path)),
                MaxWidth = 410,
                TextWrapping = TextWrapping.Wrap,
            }
            : null;
    }

    private static int CalculateAttachmentCapacity(double availableWidth)
    {
        if (availableWidth <= 0)
        {
            return 1;
        }

        return Math.Max(
            1,
            (int)Math.Floor((availableWidth + AttachmentChipGap) / (AttachmentChipWidth + AttachmentChipGap)));
    }

    private static int CalculateAttachmentCapacityWithOverflow(double availableWidth)
    {
        var attachmentWidth = availableWidth - AttachmentOverflowWidth;
        if (attachmentWidth <= 0)
        {
            return 0;
        }

        return Math.Max(
            0,
            (int)Math.Floor(attachmentWidth / (AttachmentChipWidth + AttachmentChipGap)));
    }

    private static ComposerAttachment CreateAttachment(string path)
        => ComposerAttachment.FromPath(path);

    public void ApplySettings(AgentSettings settings, TaskSettings taskSettings)
    {
        ApplyPiSnapshot(_piSnapshot, preserveSelection: true);
        SelectComboBoxValue(ModelComboBox, settings.DefaultModel);
        UpdateThinkingOptions(settings.DefaultThinkingLevel);
        SelectDefaultPermissionMode(taskSettings.PermissionMode);
    }

    private async Task RefreshPiDefaultsAsync()
    {
        try
        {
            var snapshot = await _piConfiguration.EnsureFreshSnapshotAsync();
            if (!snapshot.Available && _piSnapshot.Available)
            {
                return;
            }

            ApplyPiSnapshot(snapshot, preserveSelection: true);
        }
        finally
        {
            _isPiConfigurationLoading = false;
            UpdatePiSelectionState();
        }
    }

    private void ApplyPiSnapshot(PiConfigurationSnapshot snapshot, bool preserveSelection)
    {
        var previousModel = preserveSelection ? GetComboBoxValue(ModelComboBox) : null;
        var previousThinkingLevel = preserveSelection ? GetComboBoxValue(ThinkingComboBox) : null;
        _piSnapshot = snapshot;
        if (snapshot.Available && snapshot.Models.Count > 0)
        {
            _settings.TryMigrateLegacyModelVisibility(
                snapshot.Models.Select(model => $"{model.Provider}/{model.Id}").ToArray(),
                snapshot.EnabledModels,
                out _);
        }
        _modelChoices.Clear();
        var hiddenModels = new HashSet<string>(
            _settings.Current.ModelVisibility!.HiddenModelReferences,
            StringComparer.Ordinal);
        foreach (var model in _piSnapshot.Models.Where(model =>
                     !hiddenModels.Contains($"{model.Provider}/{model.Id}")))
        {
            var providerName = _piSnapshot.Providers.FirstOrDefault(provider => provider.Id == model.Provider)?.Name ?? model.Provider;
            _modelChoices.Add(new ModelChoice(
                model.Name,
                providerName,
                model.Id,
                $"{model.Provider}/{model.Id}",
                BuildModelTooltip(model)));
        }

        var fallback = _settings.Current.Agent.DefaultModel;
        var selectedModel = !string.IsNullOrWhiteSpace(previousModel) &&
            _piSnapshot.Models.Any(model => string.Equals(
                $"{model.Provider}/{model.Id}",
                previousModel,
                StringComparison.Ordinal))
            ? previousModel
            : !string.IsNullOrWhiteSpace(_piSnapshot.DefaultModel)
            ? _piSnapshot.DefaultModel
            : fallback;
        if (!SelectComboBoxValue(ModelComboBox, selectedModel) && ModelComboBox.Items.Count > 0)
        {
            ModelComboBox.SelectedIndex = 0;
        }

        UpdateThinkingOptions(
            !string.IsNullOrWhiteSpace(previousThinkingLevel)
                ? previousThinkingLevel
                : _piSnapshot.Available
                ? _piSnapshot.DefaultThinkingLevel
                : _settings.Current.Agent.DefaultThinkingLevel);
        UpdatePiSelectionState();
    }

    private void OnModelSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = GetComboBoxValue(ModelComboBox);
        if (!_modelSearchActive && !string.IsNullOrWhiteSpace(selected))
        {
            _modelSelectionBeforeSearch = selected;
        }

        UpdateThinkingOptions((ThinkingComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString());
        SchedulePrewarm();
    }

    private void OnPrewarmInputChanged(object sender, EventArgs e) => SchedulePrewarm();

    private void SchedulePrewarm()
    {
        if (!IsLoaded || !IsVisible)
        {
            return;
        }

        CancelPendingPrewarm();
        var cancellation = new CancellationTokenSource();
        _prewarmCancellation = cancellation;
        _ = PrepareAfterDelayAsync(cancellation);
    }

    private async Task PrepareAfterDelayAsync(CancellationTokenSource cancellation)
    {
        try
        {
            await Task.Delay(250, cancellation.Token);
            var draft = CreateDraft();
            if (string.IsNullOrWhiteSpace(draft.Model) || !Directory.Exists(draft.WorkingDirectory))
            {
                return;
            }

            await _coordinator.PrepareAsync(
                draft.WorkingDirectory,
                draft.Model,
                draft.ThinkingLevel,
                cancellation.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
            // Prewarming is opportunistic. StartAsync retains the normal cold-start fallback.
        }
        finally
        {
            if (ReferenceEquals(_prewarmCancellation, cancellation))
            {
                _prewarmCancellation = null;
            }

            cancellation.Dispose();
        }
    }

    private void CancelPendingPrewarm()
    {
        var cancellation = _prewarmCancellation;
        _prewarmCancellation = null;
        cancellation?.Cancel();
    }

    private void OnModelDropDownOpened(object sender, EventArgs e)
    {
        _modelSelectionBeforeSearch = GetComboBoxValue(ModelComboBox);
        _modelSearchActive = true;
        _modelSearchCancelled = false;
        _allowModelSearchFocusExit = false;
        _modelView.Filter = null;
        _modelView.Refresh();
        DesktopLocalizer.Apply(ModelComboBox);
        Dispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle,
            new Action(() =>
            {
                if (ModelComboBox.Template.FindName("PopupSearchBox", ModelComboBox) is System.Windows.Controls.TextBox searchBox)
                {
                    searchBox.TextChanged -= OnModelSearchTextChanged;
                    searchBox.LostKeyboardFocus -= OnModelSearchLostKeyboardFocus;
                    searchBox.PreviewKeyDown -= OnModelSearchPreviewKeyDown;
                    searchBox.Text = string.Empty;
                    searchBox.TextChanged += OnModelSearchTextChanged;
                    searchBox.LostKeyboardFocus += OnModelSearchLostKeyboardFocus;
                    searchBox.PreviewKeyDown += OnModelSearchPreviewKeyDown;
                    _ = Keyboard.Focus(searchBox);
                    searchBox.CaretIndex = 0;
                }
            }));
    }

    private void OnModelDropDownClosed(object sender, EventArgs e)
    {
        var cancelled = _modelSearchCancelled;
        _modelSearchActive = false;
        _modelSearchCancelled = false;
        _allowModelSearchFocusExit = false;
        if (ModelComboBox.Template.FindName("PopupSearchBox", ModelComboBox) is System.Windows.Controls.TextBox searchBox)
        {
            searchBox.TextChanged -= OnModelSearchTextChanged;
            searchBox.LostKeyboardFocus -= OnModelSearchLostKeyboardFocus;
            searchBox.PreviewKeyDown -= OnModelSearchPreviewKeyDown;
        }
        _modelView.Filter = null;
        _modelView.Refresh();
        var selected = cancelled
            ? _modelSelectionBeforeSearch
            : GetComboBoxValue(ModelComboBox) ?? _modelSelectionBeforeSearch;
        if (!string.IsNullOrWhiteSpace(selected))
        {
            SelectComboBoxValue(ModelComboBox, selected);
        }
    }

    private void OnModelSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_modelSearchActive || sender is not System.Windows.Controls.TextBox searchBox)
        {
            return;
        }

        var query = searchBox.Text.Trim();
        _modelView.Filter = item => item is ModelChoice choice &&
            (query.Length == 0 ||
             choice.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             choice.ProviderName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
             choice.ModelId.Contains(query, StringComparison.OrdinalIgnoreCase));
        _modelView.Refresh();
        var filtered = GetFilteredModelChoices();
        if (filtered.Count > 0 &&
            (ModelComboBox.SelectedItem is not ModelChoice current ||
             !filtered.Contains(current)))
        {
            ModelComboBox.SelectedItem = filtered[0];
            BringModelChoiceIntoView(filtered[0]);
        }
    }

    private void OnModelSearchLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_modelSearchActive ||
            _allowModelSearchFocusExit ||
            sender is not System.Windows.Controls.TextBox searchBox)
        {
            return;
        }

        Dispatcher.BeginInvoke(
            DispatcherPriority.ContextIdle,
            new Action(() =>
            {
                if (_modelSearchActive &&
                    ModelComboBox.IsDropDownOpen &&
                    !_allowModelSearchFocusExit &&
                    Mouse.LeftButton == MouseButtonState.Released &&
                    Mouse.RightButton == MouseButtonState.Released)
                {
                    _ = Keyboard.Focus(searchBox);
                }
            }));
    }

    private void OnModelSearchPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key is Key.Tab or Key.Escape)
        {
            _allowModelSearchFocusExit = true;
            if (e.Key == Key.Escape)
            {
                _modelSearchCancelled = true;
                ModelComboBox.IsDropDownOpen = false;
                ModelComboBox.Focus();
                e.Handled = true;
            }
            return;
        }

        if (e.Key is Key.Down or Key.Up)
        {
            MoveModelSearchSelection(e.Key == Key.Down ? 1 : -1);
            e.Handled = true;
            return;
        }

        if (e.Key == Key.Enter)
        {
            var filtered = GetFilteredModelChoices();
            if (filtered.Count > 0 &&
                (ModelComboBox.SelectedItem is not ModelChoice current || !filtered.Contains(current)))
            {
                ModelComboBox.SelectedItem = filtered[0];
            }
            _modelSearchCancelled = false;
            _allowModelSearchFocusExit = true;
            ModelComboBox.IsDropDownOpen = false;
            ModelComboBox.Focus();
            e.Handled = true;
        }
    }

    private IReadOnlyList<ModelChoice> GetFilteredModelChoices() =>
        _modelView.Cast<ModelChoice>().ToArray();

    private void MoveModelSearchSelection(int delta)
    {
        var filtered = GetFilteredModelChoices();
        if (filtered.Count == 0)
        {
            return;
        }

        var currentIndex = ModelComboBox.SelectedItem is ModelChoice current
            ? Array.IndexOf(filtered.ToArray(), current)
            : -1;
        var nextIndex = currentIndex < 0
            ? (delta > 0 ? 0 : filtered.Count - 1)
            : Math.Clamp(currentIndex + delta, 0, filtered.Count - 1);
        var nextChoice = filtered[nextIndex];
        ModelComboBox.SelectedItem = nextChoice;
        BringModelChoiceIntoView(nextChoice);
    }

    private void BringModelChoiceIntoView(ModelChoice choice)
    {
        if (ModelComboBox.ItemContainerGenerator.ContainerFromItem(choice) is FrameworkElement container)
        {
            container.BringIntoView();
        }
    }

    private void UpdateThinkingOptions(string? preferredLevel)
    {
        var modelReference = GetComboBoxValue(ModelComboBox);
        var model = _piSnapshot.Models.FirstOrDefault(candidate =>
            string.Equals($"{candidate.Provider}/{candidate.Id}", modelReference, StringComparison.Ordinal));
        if (model is null)
        {
            ThinkingComboBox.Items.Clear();
            UpdatePiSelectionState();
            return;
        }

        var levels = model?.ThinkingLevels is { Count: > 0 }
            ? model.ThinkingLevels
            : ["off", "minimal", "low", "medium", "high", "xhigh", "max"];
        var current = preferredLevel ?? (ThinkingComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "high";
        ThinkingComboBox.Items.Clear();
        foreach (var level in levels)
        {
            ThinkingComboBox.Items.Add(new ComboBoxItem { Content = ThinkingLevelLabel(level), Tag = level });
        }

        if (!SelectComboBoxValue(ThinkingComboBox, current) && ThinkingComboBox.Items.Count > 0)
        {
            var highIndex = Array.FindIndex(levels.ToArray(), level => level == "high");
            ThinkingComboBox.SelectedIndex = highIndex >= 0 ? highIndex : 0;
        }

        UpdatePiSelectionState();
    }

    private void UpdatePiSelectionState()
    {
        var hasModels = _modelChoices.Count > 0;
        var hasModelSelection = GetComboBoxValue(ModelComboBox) is not null;
        var hasThinkingLevels = ThinkingComboBox.Items.Count > 0;
        var hasThinkingSelection = GetComboBoxValue(ThinkingComboBox) is not null;

        ModelComboBox.IsEnabled = hasModels;
        ThinkingComboBox.IsEnabled = hasModelSelection && hasThinkingLevels;
        ModelPlaceholderText.Text = _isPiConfigurationLoading
            ? DesktopLocalizer.Text("正在获取 Pi 模型…", "Loading Pi models…")
            : hasModels ? DesktopLocalizer.Text("选择模型", "Select a model") : DesktopLocalizer.Text("暂无可用模型", "No models available");
        ThinkingPlaceholderText.Text = _isPiConfigurationLoading
            ? DesktopLocalizer.Text("正在获取推理等级…", "Loading reasoning levels…")
            : hasThinkingLevels ? DesktopLocalizer.Text("选择推理等级", "Select a reasoning level") : DesktopLocalizer.Text("暂无可用推理等级", "No reasoning levels available");
        ModelPlaceholderText.Visibility = hasModelSelection ? Visibility.Collapsed : Visibility.Visible;
        ThinkingPlaceholderText.Visibility = hasThinkingSelection ? Visibility.Collapsed : Visibility.Visible;
    }

    private static bool SelectComboBoxValue(System.Windows.Controls.ComboBox comboBox, string? value)
    {
        foreach (var item in comboBox.Items)
        {
            var itemValue = item switch
            {
                ComboBoxItem comboBoxItem => comboBoxItem.Tag?.ToString(),
                ModelChoice modelChoice => modelChoice.Reference,
                _ => null,
            };
            if (string.Equals(itemValue, value, StringComparison.OrdinalIgnoreCase))
            {
                comboBox.SelectedItem = item;
                return true;
            }
        }

        return false;
    }

    private void SelectDefaultPermissionMode(string? value)
    {
        var normalized = string.Equals(value, "read-only", StringComparison.OrdinalIgnoreCase)
            ? "read-only"
            : "standard";
        _suppressPermissionSelectionChanged = true;
        try
        {
            SelectComboBoxValue(PermissionComboBox, normalized);
            _previousPermissionMode = normalized;
            UpdatePermissionVisualState(normalized);
            FullAccessConfirmationOverlay.Visibility = Visibility.Collapsed;
        }
        finally
        {
            _suppressPermissionSelectionChanged = false;
        }
    }

    private static string? GetComboBoxValue(System.Windows.Controls.ComboBox comboBox) => comboBox.SelectedItem switch
    {
        ComboBoxItem item => item.Tag?.ToString(),
        ModelChoice choice => choice.Reference,
        _ => null,
    };

    private static string BuildModelTooltip(PiModelInfo model) => string.Join(
        Environment.NewLine,
        DesktopLocalizer.Text($"上下文窗口：{model.ContextWindow:N0} tokens", $"Context window: {model.ContextWindow:N0} tokens"),
        DesktopLocalizer.Text($"推理：{(model.Reasoning ? "支持" : "不支持")}", $"Reasoning: {(model.Reasoning ? "Supported" : "Not supported")}"),
        DesktopLocalizer.Text($"图像输入：{(model.Input.Contains("image", StringComparer.OrdinalIgnoreCase) ? "支持" : "不支持")}", $"Image input: {(model.Input.Contains("image", StringComparer.OrdinalIgnoreCase) ? "Supported" : "Not supported")}"));

    private sealed record ModelChoice(
        string Name,
        string ProviderName,
        string ModelId,
        string Reference,
        string Tooltip);

    private sealed record PromptTemplateChoice(
        string GroupName,
        string DisplayName,
        string Prompt,
        string TargetLabel,
        string? Model,
        string? ThinkingLevel,
        string? PermissionMode)
    {
        public string PromptPreview { get; } = string.Join(
            ' ',
            Prompt.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string ThinkingLevelLabel(string level) => level switch
    {
        "off" => DesktopLocalizer.Text("关闭", "None"),
        "minimal" => DesktopLocalizer.Text("最小", "Minimal"),
        "low" => DesktopLocalizer.Text("低", "Low"),
        "medium" => DesktopLocalizer.Text("中", "Medium"),
        "high" => DesktopLocalizer.Text("高", "High"),
        "xhigh" => DesktopLocalizer.Text("超高", "Xhigh"),
        "max" => DesktopLocalizer.Text("最大", "Max"),
        _ => level,
    };

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(IntPtr windowHandle);
}
