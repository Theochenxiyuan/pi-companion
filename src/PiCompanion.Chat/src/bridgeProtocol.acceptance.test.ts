import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'
import { bridgeProtocolVersion } from './types/bridge'

describe('desktop bridge protocol contract', () => {
  it('keeps the Web app and desktop host on the same protocol version', () => {
    const desktopContracts = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/ChatHost/BridgeContracts.cs',
    ), 'utf8')
    const desktopVersion = Number(desktopContracts.match(/ProtocolVersion\s*=\s*(\d+)/)?.[1])

    expect(desktopVersion).toBe(bridgeProtocolVersion)
  })

  it('routes shell actions through the unified header and persists conversation detail', () => {
    const appSettings = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Application/Settings/AppSettings.cs',
    ), 'utf8')
    const mainWindowXaml = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml',
    ), 'utf8')
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')

    expect(appSettings).toContain('string? ConversationDetailLevel = "normal"')
    expect(appSettings).toContain('["summary", "normal", "verbose"]')

    // Windows owns the app identity; Vue owns task context and the menu without a second native row.
    expect(mainWindowXaml).toContain('Title="Pi Companion — 智能体对话"')
    expect(mainWindowXaml).not.toContain('Height="52"')
    expect(mainWindowXaml).not.toContain('<Window.Resources>')
    expect(mainWindowXaml).not.toContain('ChatMoreMenu')
    expect(mainWindowXaml).not.toContain('MoreButton')
    expect(mainWindowXaml).not.toContain('OnMoreClick')
    expect(mainWindowXaml).not.toContain('OnConversationDetailClick')
    expect(mainWindowXaml).not.toContain('OnToggleMonitorClick')
    expect(mainWindowXaml).not.toContain('OnExitClick')
    expect(mainWindowXaml).toContain('<wv2:WebView2 x:Name="ChatWebView"')
    expect(mainWindowXaml).toContain('x:Name="LoadingPanel"')

    // Native operations moved to the WebView bridge switch.
    expect(mainWindow).toContain('case "ToggleMonitor":')
    expect(mainWindow).toContain('_toggleMonitor();')
    expect(mainWindow).toContain('case "SetConversationDetailLevel":')
    expect(mainWindow).toContain('var detailLevel = ReadString(payload, "detailLevel");')
    expect(mainWindow).toContain('detailLevel is not ("summary" or "normal" or "verbose")')
    expect(mainWindow).toContain('General = current.General with { ConversationDetailLevel = detailLevel }')
    expect(mainWindow).toContain('_applySettings(saved);')
    expect(mainWindow).toContain('PostSettingsSnapshot();')
    expect(mainWindow).toContain('case "ExitApplication":')
    expect(mainWindow).toContain('_exit();')

    expect(mainWindow).not.toContain('OnMoreClick')
    expect(mainWindow).not.toContain('PlaceMoreMenu')
    expect(mainWindow).not.toContain('OnConversationDetailClick')
    expect(mainWindow).not.toContain('RefreshConversationDetailMenu')
    expect(mainWindow).not.toContain('OnToggleMonitorClick')
    expect(mainWindow).not.toContain('OnExitClick')
    expect(mainWindow).not.toContain('MoreButton')
    expect(mainWindow).not.toContain('OnChatMoreMenuOpened')
    expect(mainWindow).not.toContain('OnConversationDetailSubmenuOpened')
  })

  it('keeps model visibility in Companion while retaining the Pi scope only for migration', () => {
    const appSettings = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Application/Settings/AppSettings.cs',
    ), 'utf8')
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')
    const promptComposer = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/PromptComposer/PromptComposerWindow.xaml.cs',
    ), 'utf8')
    const piSettings = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Extension/pi-settings.mjs',
    ), 'utf8')

    expect(appSettings).toContain('IReadOnlyList<string> HiddenModelReferences')
    expect(appSettings).toContain('TryMigrateLegacyModelVisibility')
    expect(promptComposer).toContain('_settings.Current.ModelVisibility!.HiddenModelReferences')
    expect(mainWindow).not.toContain('case "SavePiEnabledModels":')
    expect(piSettings).not.toContain("input.action === 'save-enabled-models'")
  })

  it('contracts grouped native discovery, guarded removal, and direct local import', () => {
    const desktopContracts = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/ChatHost/BridgeContracts.cs',
    ), 'utf8')
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')
    const rpcBackend = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Application/PiRpc/PiRpcBackend.cs',
    ), 'utf8')
    const metadataGenerator = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Application/Tasks/PiTaskMetadataGenerator.cs',
    ), 'utf8')

    expect(bridgeProtocolVersion).toBe(67)
    expect(mainWindow).toContain('case "SetWorkspaceTrustDecision":')
    expect(mainWindow).toContain('case "LoadSkills":')
    expect(mainWindow).toContain('case "TrustSkillWorkspace":')
    expect(mainWindow).toContain('case "RemoveSkillInstallation":')
    expect(mainWindow).toContain('case "BeginSkillImport":')
    expect(mainWindow).toContain('case "PrepareSkillImport":')
    expect(mainWindow).toContain('case "ConfirmSkillImport":')
    expect(mainWindow).toContain('case "CancelSkillImport":')
    expect([...mainWindow.matchAll(/case "([^"]*Skill[^"]*)":/gu)]
      .map(match => match[1])).toEqual([
        'LoadSkills',
        'TrustSkillWorkspace',
        'RemoveSkillInstallation',
        'BeginSkillImport',
        'PrepareSkillImport',
        'ConfirmSkillImport',
        'CancelSkillImport',
      ])
    expect(mainWindow).toContain('"SkillsLoaded",')
    expect(mainWindow).toContain('"SkillRemovalCompleted",')
    expect(mainWindow).toContain('"SkillWorkspaceTrustCompleted",')
    expect(mainWindow).toContain('"SkillImportSourceInspected",')
    expect(mainWindow).toContain('"SkillImportReady",')
    expect(mainWindow).toContain('"SkillImportCompleted",')
    expect(mainWindow).toContain('PostMessage(')
    expect(mainWindow).toContain('new SkillDiscoveryWorkspace(')
    expect(desktopContracts).toContain('internal sealed record LoadSkillsRequestDto(')
    expect(desktopContracts).toContain('internal sealed record TrustSkillWorkspaceRequestDto(')
    expect(desktopContracts).toContain('internal sealed record SetWorkspaceTrustDecisionRequestDto(')
    expect(desktopContracts).toContain('internal sealed record SkillsLoadedDto(')
    expect(desktopContracts).toContain('internal sealed record DiscoveredSkillDto(')
    expect(desktopContracts).toContain('internal sealed record SkillContentVariantDto(')
    expect(desktopContracts).toContain('internal sealed record SkillInstallationDto(')
    expect(desktopContracts).toContain('internal sealed record SkillOriginDto(')
    expect(desktopContracts).toContain('bool IsCompatibilityLink,')
    expect(desktopContracts).toContain('string? LinkTarget);')
    expect([...desktopContracts.matchAll(/"(skill-[^"]+)"/gu)]
      .map(match => match[1])).toEqual([
        'skill-native-discovery',
        'skill-content-fingerprints',
        'skill-pi-removal',
        'skill-local-direct-import',
        'skill-workspace-trust',
      ])
    expect(rpcBackend).not.toContain('"--no-skills"')
    expect(rpcBackend).not.toContain('"--skill"')
    expect(metadataGenerator).not.toContain('"--no-skills"')
  })

  it('exposes persisted task templates as reusable composer drafts', () => {
    const desktopContracts = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/ChatHost/BridgeContracts.cs',
    ), 'utf8')
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')
    const promptComposerXaml = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/PromptComposer/PromptComposerWindow.xaml',
    ), 'utf8')
    const promptComposer = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/PromptComposer/PromptComposerWindow.xaml.cs',
    ), 'utf8')
    const desktopLocalizer = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/Localization/DesktopLocalizer.cs',
    ), 'utf8')

    expect(desktopContracts).toContain('"task-templates"')
    expect(desktopContracts).toContain('IReadOnlyList<TaskTemplateDto> TaskTemplates')
    expect(desktopContracts).toContain('internal sealed record SaveTaskTemplateRequestDto(')
    expect(desktopContracts).toContain('internal sealed record DeleteTaskTemplateRequestDto(')
    expect(mainWindow).toContain('case "SaveTaskTemplate":')
    expect(mainWindow).toContain('case "DeleteTaskTemplate":')
    expect(mainWindow).toContain('"TaskTemplatesUpdated"')
    expect(mainWindow).not.toContain('case "RunTaskTemplate":')
    expect(promptComposerXaml).toContain('x:Name="TaskTemplatePopup"')
    expect(promptComposerXaml).toContain('x:Name="TaskTemplateSearchBox"')
    expect(promptComposerXaml).toContain('TextChanged="OnTaskTemplateSearchTextChanged"')
    expect(promptComposerXaml).toContain('Text="未找到匹配的模板"')
    expect(promptComposerXaml).toContain('<Setter Property="MaxHeight" Value="64" />')
    expect(promptComposerXaml).toContain('Text="{Binding PromptPreview}"')
    expect(promptComposerXaml).toContain('TextWrapping="NoWrap"')
    expect(promptComposerXaml).toContain('PreviewMouseLeftButtonUp="OnTaskTemplateListPreviewMouseLeftButtonUp"')
    expect(promptComposer).toContain('foreach (var template in _coordinator.TaskTemplates)')
    expect(promptComposer).toContain('template.TargetKind == TaskTemplateTargetKind.GeneralChat')
    expect(promptComposer).toContain('choice.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)')
    expect(promptComposer).toContain('Keyboard.Focus(TaskTemplateSearchBox)')
    expect(promptComposer).toContain('private void ApplyTaskTemplate(PromptTemplateChoice template)')
    expect(promptComposer).toContain('PromptTextBox.Text = template.Prompt;')
    expect(promptComposer).toContain('public string PromptPreview { get; } = string.Join(')
    expect(promptComposer).toContain('Prompt.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)')
    expect(promptComposerXaml).toContain('x:Name="WorkspaceTrustConfirmationOverlay"')
    expect(promptComposerXaml).toContain('Content="不信任并开始"')
    expect(promptComposerXaml).toContain('Content="信任并开始"')
    expect(promptComposer).toContain('_piProjectTrust.GetStatus(draft.WorkingDirectory)')
    expect(promptComposer).toContain('_piProjectTrust.SetDecision(draft.WorkingDirectory, trusted)')
    expect(promptComposer).toContain('await StartDraftAsync(draft);')
    expect(promptComposer).toContain('"off" => DesktopLocalizer.Text("关闭", "None")')
    expect(promptComposer).toContain('"high" => DesktopLocalizer.Text("高", "High")')
    expect(promptComposer).toContain('"max" => DesktopLocalizer.Text("最大", "Max")')
    expect(desktopLocalizer).toContain('["任务模板 ▾"] = "Task templates ▾"')
    expect(desktopLocalizer).toContain('["搜索任务模板"] = "Search task templates"')
  })

  it('drops stale task execution-default updates during task handoff', () => {
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')
    const app = readFileSync(resolve(process.cwd(), 'src/App.vue'), 'utf8')

    expect(mainWindow).toContain('if (_coordinator.Current?.TaskId == taskId)')
    expect(app).toContain('current.id !== taskId')
    expect(app).toContain('if (executionDefaultsTimer) window.clearTimeout(executionDefaultsTimer)')
    expect(app).toContain('store.bridgeError = null')
  })

  it('opens a Monitor-created task in the chat view', () => {
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')
    const openNewTask = mainWindow.match(
      /public void OpenNewTask\(\)[\s\S]*?\n    \}\n\n    private async void OnLoaded/u,
    )?.[0]

    expect(openNewTask).toContain('BeginNewTask();')
    expect(openNewTask).toContain('_openCurrentTaskWhenReady = true;')
    expect(openNewTask).toContain('PostOpenCurrentTask();')
  })

  it('owns clipboard images from draft removal through task asset promotion', () => {
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')
    const attachmentStaging = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Application/Tasks/AttachmentStagingService.cs',
    ), 'utf8')
    const composerDraft = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/Shell/ComposerDraft.cs',
    ), 'utf8')

    expect(mainWindow).toContain('case "AddClipboardImageAttachment":')
    expect(mainWindow).toContain('Convert.FromBase64String(ReadString(payload, "data"))')
    expect(mainWindow).toContain('Path.Combine(GetDataDirectory(), "clipboard-attachments")')
    expect(mainWindow).toContain('AddAttachments(payload, [path]);')
    expect(mainWindow).toContain('_clipboardDraftAttachments.Add(path);')
    expect(mainWindow).toContain('DeleteClipboardDraftAttachment(path);')
    expect(mainWindow).toContain('ReadOptionalString(payload, "prompt") ?? string.Empty')
    expect(mainWindow).toContain('string.IsNullOrWhiteSpace(prompt) && composerAttachments.Count == 0')
    expect(mainWindow).toContain('private const int MaximumClipboardImageBytes = 10 * 1024 * 1024;')
    expect(attachmentStaging).toContain('IReadOnlyList<string> PersistentPaths')
    expect(attachmentStaging).toContain('Path.Combine(taskRoot, "assets")')
    expect(attachmentStaging).toContain('persistentPaths.Add(assetDestination);')
    expect(attachmentStaging).toContain('DeleteFile(source);')
    expect(composerDraft).toContain('string? PreviewDataUrl = null')
    expect(composerDraft).toContain('data:image/png;base64,')
  })

  it('validates workspace location actions in the desktop host', () => {
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')

    expect(mainWindow).toContain('case "OpenWorkspaceLocation":')
    expect(mainWindow).toContain('current?.HasUserWorkspace != true')
    expect(mainWindow).toContain('var workingDirectory = RequireCurrentWorkspace(payload);')
    expect(mainWindow).toContain('ProcessStartInfo("wt.exe")')
    expect(mainWindow).toContain('System.Windows.Clipboard.SetText(workingDirectory)')
  })

  it('creates independent workspaces and resolves workspace shortcuts by id', () => {
    const mainWindow = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/MainWindow.xaml.cs',
    ), 'utf8')

    expect(mainWindow).toContain('case "CreateWorkspace":')
    expect(mainWindow).toContain('case "HideWorkspace":')
    expect(mainWindow).toContain('case "NewTaskInWorkspace":')
    expect(mainWindow).toContain('_coordinator.CreateWorkspace(dialog.FolderName)')
    expect(mainWindow).toContain('candidate.Id == workspaceId')
  })

  it('switches the focused task from an actual-position Monitor wheel picker', () => {
    const monitorXaml = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/Monitor/MonitorWindow.xaml',
    ), 'utf8')
    const monitorCode = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/Monitor/MonitorWindow.xaml.cs',
    ), 'utf8')

    expect(monitorXaml).toContain('x:Name="HeaderTitleButton"')
    expect(monitorXaml.match(/x:Name="HeaderTitleButton"/gu)).toHaveLength(1)
    expect(monitorXaml).toContain('PreviewMouseLeftButtonDown="OnTaskSelectorMouseDown"')
    expect(monitorXaml).toContain('x:Name="TaskPickerPopup"')
    expect(monitorXaml).toContain('x:Name="TaskPickerList"')
    expect(monitorXaml).toContain('<Border Width="310"')
    expect(monitorXaml).toContain('x:Name="HeaderTaskScrollCue"')
    expect(monitorXaml).toContain('ContextMenuService.ShowOnDisabled="True"')
    expect(monitorXaml).toContain('StaysOpen="False"')
    expect(monitorXaml).toContain('PreviewMouseWheel="OnTaskPickerMouseWheel"')
    expect(monitorXaml).toContain('PreviewMouseLeftButtonDown="OnTaskPickerItemClick"')
    expect(monitorXaml).toContain('PreviewKeyDown="OnTaskPickerKeyDown"')
    expect(monitorXaml).toContain('SelectionChanged="OnTaskPickerSelectionChanged"')
    expect(monitorXaml).toContain('x:Name="TaskStatusDot"')
    expect(monitorXaml).not.toContain('TargetName="TaskStatusDot" Property="Visibility"')
    expect(monitorXaml).not.toContain('MonitorTaskSelectorContextMenu')
    expect(monitorCode).toContain('private const int RecentTaskChoiceLimit = 5;')
    const buildTaskChoices = monitorCode.match(
      /private IReadOnlyList<MonitorTaskChoice> BuildTaskChoices\(\)[\s\S]*?private MonitorTaskChoice CreateTaskChoice/u,
    )?.[0]
    expect(buildTaskChoices).toContain('_coordinator.RecentTasks')
    expect(buildTaskChoices).toContain('.Take(RecentTaskChoiceLimit)')
    expect(buildTaskChoices).not.toContain('_coordinator.ActiveTasks')
    expect(monitorCode).toContain('_coordinator.SelectTask(taskId);')
    expect(monitorCode).toContain('DispatcherPriority.Input')
    expect(monitorCode).toContain('TaskPickerPopup.IsOpen = true')
    expect(monitorCode).toContain('var hasAlternativeTask = choices.Any(choice => !choice.IsCurrent);')
    expect(monitorCode).toContain('if (!choices.Any(choice => !choice.IsCurrent))')
    expect(monitorCode).not.toContain('OnViewAllTasksClick')
    expect(monitorCode).not.toContain('new Separator')
    expect(monitorCode).not.toContain('WpfMenuItem')
    expect(monitorCode).toContain('TaskPickerPopup.CustomPopupPlacementCallback = PlaceTaskPicker')
    expect(monitorCode).toContain('selectedIndex * TaskPickerRowHeight')
    expect(monitorCode).toContain('(targetSize.Width - popupSize.Width) / 2')
    expect(monitorCode).toContain('AlignTaskPickerWithinWorkArea()')
    expect(monitorCode).toContain('target.PointToScreen(')
    expect(monitorCode).toContain('WindowPlacementService.PositionPopupWithinWorkArea(')
    expect(monitorCode).toContain('TaskPickerWheelThreshold = 120')
    expect(monitorCode).toContain('TaskPickerWheelThrottleMilliseconds = 90')
    expect(monitorCode).toContain('MoveTaskPickerSelection(direction)')
    expect(monitorCode).toContain('TaskPickerAutoCloseDelayMilliseconds = 500')
    expect(monitorCode).toContain('var openedForWheel = !TaskPickerPopup.IsOpen')
    expect(monitorCode).toContain('OpenTaskPicker(button, focusList: false)')
    expect(monitorCode).toContain('_taskPickerAutoCloseTimer.Start()')
    expect(monitorCode).toContain('TaskPickerPopup.IsOpen = false;')
  })

  it('uses the non-interactive Monitor surface as the drag region', () => {
    const monitorXaml = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/Monitor/MonitorWindow.xaml',
    ), 'utf8')
    const monitorCode = readFileSync(resolve(
      process.cwd(),
      '../PiCompanion.Desktop/Monitor/MonitorWindow.xaml.cs',
    ), 'utf8')

    expect(monitorXaml).toContain('PreviewMouseDown="OnDragSurfaceMouseLeftButtonDown"')
    expect(monitorXaml).not.toContain('PreviewMouseUp="OnDragSurfaceMouseLeftButtonUp"')
    expect(monitorXaml).not.toContain('PreviewMouseMove="OnDragSurfaceMouseMove"')
    expect(monitorCode).toContain('DragMove();')
    expect(monitorCode).not.toContain('RootBorder.CaptureMouse()')
    expect(monitorCode).toContain('HeaderTitleButton.IsMouseOver')
    expect(monitorCode).not.toContain('handledEventsToo: true')
    expect(monitorCode).toContain('IsDragInteractionSource(e.OriginalSource as DependencyObject)')
    expect(monitorCode).toContain('FindVisualAncestor<WpfButtonBase>(source)')
    expect(monitorCode).toContain('FindVisualAncestor<WpfTextBoxBase>(source)')
    expect(monitorCode).toMatch(
      /private void OnMouseDoubleClick[\s\S]*?IsDragInteractionSource\(e\.OriginalSource as DependencyObject\)/u,
    )
  })
})
