# UI 全面审核与阶段性修复计划

> 计划文档：本文记录 2026-11-29 对当前 `main`（基线提交 `596b50c`）所做的 UI 全面审核结论，以及据此制定的分阶段修复计划。阶段 1（`b3c6198`）、阶段 2（`56d6c3f`、`1143a23`）、阶段 3（`893cbcc`、`851b4c1`）与阶段 4（批次 A、批次 B、批次 C：UI-401～UI-415 与 7.3 护栏）已全部实施（见 7.4 实施记录）。行号以基线提交为准，代码移动后请按选择器或符号名重新定位。
>
> 路径约定：任务表中 Vue 相关路径相对 `src/PiCompanion.Chat/src`，WPF 相关路径相对 `src/PiCompanion.Desktop`，token 源为仓库根目录下的 `design/design-tokens.json`。

## 1. 结论摘要

整体底子良好：设计 token 单一来源并同时生成 CSS / XAML / C#，深浅主题完整，手写样式中硬编码颜色为 0，字号 token 采纳率超过 99%，共享组件基于 reka-ui 无障碍 primitive，已有 `prefers-reduced-motion` 降级，切换语言时同步 `<html lang>`。

主要问题集中在五个方面：

1. **最小窗口宽度与窄屏布局**：940px 下手动展开右侧栏会遮挡顶栏按钮并导致无法收起；760px 以下图标栏的任务项变成空白块。
2. **中文输入法冲突**：所有键盘处理均未检查 `isComposing`，拼音选词的回车会被补全逻辑拦截。
3. **键盘与读屏可用性**：Monitor 的审批按钮不可聚焦，`UiSelect` 无方向键导航，全局 Escape 会越级关闭设置窗口，多处表单缺少可访问名称。
4. **浅色主题与对比度**：焦点环在两套主题下都低于 3:1，浅色次级文字约 4.24:1，遮罩与阴影在浅色下仍为近黑色。
5. **本地化残留与设计系统漂移**：英文界面残留中文，推理等级等文案写死英文；间距、圆角、z-index 大量偏离 token。

## 2. 审核范围与方法

| 范围 | 方法 | 证据强度 |
| --- | --- | --- |
| Vue Agent Chat（`src/PiCompanion.Chat`） | Vite 开发预览（`?preview=transcript` / `settings` / `commit-diff`）+ Edge 无头浏览器截图；覆盖深色/浅色、1440/1280/1100/940/720/640 宽度、中英文界面；实测 Tab 遍历、Escape 行为、文字对比度扫描、布局溢出测量 | 运行时实测 + 源码 |
| WPF 桌面壳（Monitor、Prompt Composer、MainWindow、托盘、主题） | 源码审读，关键位置逐条核对 | 仅源码，**未运行真实桌面程序** |
| 样式体系（`styles.css`、`ui-components.css`、9 个 scoped 组件） | 按模式计数统计 token 采纳率、焦点样式、断点、死类 | 源码统计 |

限制：开发预览使用假数据，没有真实 WebView2 Bridge，因此 Bridge 超时、托盘、Monitor 动画等行为未在运行时验证。

本文用以下标记区分证据来源：**[实测]** 在预览页面复现；**[源码]** 通过阅读源码确认。

## 3. 严重级别与阶段划分

| 级别 | 含义 |
| --- | --- |
| P0 | 阻断主流程或导致数据/状态风险，必须优先修复 |
| P1 | 明显影响可用性、可访问性或语言正确性 |
| P2 | 体验或一致性问题，可随相关改动一起处理 |
| P3 | 维护性与长期质量改进 |

| 阶段 | 主题 | 预估工作量 | 依赖 |
| --- | --- | --- | --- |
| 阶段 1 | 阻断缺陷与低成本高收益修复 | 3～5 个工作日 | 无 |
| 阶段 2 | 布局与窗口健壮性 | 5～7 个工作日 | 阶段 1 的 token 调整 |
| 阶段 3 | 键盘操作与辅助技术 | 7～10 个工作日 | 阶段 2 的布局结构（抽屉、图标栏） |
| 阶段 4 | 设计系统收敛与主题完善 | 持续进行，可拆多个 PR | 阶段 1～3 稳定后进行，避免大面积冲突 |

每个阶段建议拆成若干独立 PR，按 Vue 与 WPF 分开提交，便于回归。

---

## 4. 阶段 1：阻断缺陷与低成本高收益修复

目标：消除会让用户卡住或误操作的问题，修正一次即可全局见效的 token 与文案。

### 4.1 任务清单

| ID | 级别 | 问题 | 位置 | 修复方案 |
| --- | --- | --- | --- | --- |
| UI-101 | P0 | **[源码]** 输入法组字期间按 Enter 会被补全逻辑拦截并选中第一条建议；Esc 取消组字也会关掉补全列表。全仓库无 `isComposing` 检查 | `components/ComposerPanel.vue:205-233`；`components/WorkspaceGitPanel.vue:448`；`components/LocalMessageEditorDialog.vue:65-66` | 所有键盘处理入口加 `if (event.isComposing \|\| event.keyCode === 229) return`；建议抽成共享工具函数 |
| UI-102 | P0 | **[实测]** 设置中打开下拉框后按 Esc，整个设置窗口被关闭；嵌套确认弹窗同理 | `App.vue:1171-1191`（`window` 级 Escape）；`components/ui/UiSelect.vue` 的 Escape 处理未 `stopPropagation` | 删除 `App.vue` 中与 `UiDialog` 重复的 Escape 关闭逻辑（reka-ui 已处理顶层优先与焦点归还），仅保留非弹窗浮层；`UiSelect` 处理 Escape 时阻止冒泡 |
| UI-103 | P0 | **[源码]** Git“中止操作”会丢弃冲突解决进度，“变基”会改写历史，点击即执行 | `components/WorkspaceGitPanel.vue:470, 513-518` | 接入 `UiDialog alert` 二次确认，说明影响范围（目标分支、将丢弃的内容） |
| UI-104 | P1 | **[实测]** 焦点环使用 tone-9：深色 `#555555` 对近黑背景约 2.6:1，浅色 `#b5b5b5` 对白底约 2.0:1，均低于 WCAG 非文本 3:1 | `design/design-tokens.json` 的 `semanticRoles.focusRing` | 改为 `tone-12`（深色 `#a0a0a0` 约 7.5:1，浅色 `#5f5f5f` 约 6:1），重新生成 token；Vue 与 WPF 同步生效 |
| UI-105 | P1 | **[实测]** 浅色主题次级文字 `#737373` 对侧栏 `#f2f2f2` 仅 4.24:1（侧栏时间、工作区名、“任务”标题、`Ctrl N`、定时任务表头与暂停行） | `design/design-tokens.json` 浅色 `tones[10]` | 浅色 tone-11 调深到 `#6b6b6b` 或更深（约 4.7:1）；调整后重跑对比度扫描，确认没有连带问题 |
| UI-106 | P1 | **[源码]** 遮罩 token 在浅色下仍为近黑；浅色主题图片附件关闭按钮为 `#202020` 文字配 `rgb(11 11 11 / 88%)` 背景，几乎不可见 | `color-tokens.css` 浅色 `--color-overlay*`；`styles.css:1528` `.draft-attachment.draft-image-attachment button` | 新增 `--color-on-overlay`（固定浅色前景）；该按钮改用它 |
| UI-107 | P1 | **[源码]** Prompt Composer“启用完全访问”按钮红底配主文字色，浅色约 2.9:1、深色约 3.0:1 | `PromptComposer/PromptComposerWindow.xaml:708-711` | 新增 `DangerForegroundBrush`（或调深 `DangerBrush` 配白字），两套主题均 ≥ 4.5:1 |
| UI-108 | P1 | **[源码]** MCP 表单 8 个字段用 `<span>` 充当标签，输入框无可访问名称，点击标签也不能聚焦 | `components/McpSettings.vue:268-286` | 改为 `<label>` 包裹或用 `useId()` 关联 `for` / `id` |
| UI-109 | P1 | **[源码]** `UiSwitch` 插槽文字与 `SwitchRoot` 无关联，读屏读不出开关名，点击文字不切换 | `components/ui/UiSwitch.vue:25-36` | 为标签生成 `id` 并在未传 `aria-label` 时绑定 `aria-labelledby`；外层改为可点击的 `<label>` |
| UI-110 | P1 | **[实测]** 英文界面残留中文：信任徽章名称“查看或更改工作区信任：Trusted”、对话区区域名“对话记录” | `App.vue`（信任徽章 `aria-label`、对话 `region` 标签） | 纳入 `t()` 并补齐英文词条 |
| UI-111 | P1 | **[实测]** 英文界面定时任务频率显示 “Every Mon、Wed”（中文顿号） | `components/ScheduledTaskRow.vue:55` | 改用 `Intl.ListFormat(locale, { style: 'short', type: 'conjunction' })` |
| UI-112 | P1 | **[源码]** 推理等级在中文界面显示英文（None / Minimal / High），Vue 与 WPF 两处写死 | `components/SettingsModal.vue:896`；`Localization/DesktopLocalizer.cs:177-197` | 两处统一走本地化词条 |
| UI-113 | P1 | **[源码]** 托盘提示写死开发代号 “Pi Companion — Explorer to Composer”，不随语言切换 | `Tray/TrayIconService.cs:33` | 改为本地化产品名，并在 `RefreshLocalization()` 中同步更新 |
| UI-114 | P2 | **[实测]** 语言下拉中显示“英语”，惯例应显示该语言自身名称 | 设置页语言选项 | 选项固定显示 “简体中文” / “English” |
| UI-115 | P1 | **[源码]** Bridge 就绪 10 秒超时后强制显示可能未就绪的 WebView，用户看到无响应空壳 | `MainWindow.xaml.cs:422-426` | 超时改为调用已有的加载错误页，提供“重试 / 复制诊断信息” |
| UI-116 | P2 | **[源码]** 待发送队列删除按钮名称为“取消”，实际为删除；Git 单文件暂存按钮只有 `−` / `+` 符号 | `components/ComposerPanel.vue:410-418`；`components/WorkspaceGitPanel.vue:369, 404` | 改为“移除待发送消息”；暂存按钮补带文件路径的 `aria-label`，符号 `aria-hidden` |

### 4.2 验收标准

- 拼音输入法下在 `/` 补全出现时按 Enter 只确认候选词，不选中补全项。
- 在设置中打开任一下拉或确认层后按 Esc，只关闭最顶层浮层。
- 对比度扫描：深浅主题下非禁用正文文字 ≥ 4.5:1，焦点环 ≥ 3:1。
- 英文界面主流程（对话、管理页、定时任务、设置）可见文字与可访问名称中无中文残留（用户数据除外）。
- 中止、变基操作必须经过确认。

### 4.3 自动化护栏

- 扩展 `color-tokens.acceptance.test.ts`：按语义角色组合（正文/次级文字 × 画布/侧栏/表面、焦点环 × 背景）断言最小对比度，防止 token 回退。
- `ComposerPanel.acceptance.test.ts` 增加 `isComposing: true` 的 Enter / Escape 用例。
- `App.acceptance.test.ts` 增加“设置内打开下拉后 Escape 不关闭设置”用例。
- `i18n/index.test.ts` 增加中英文键集合一致性检查（如尚未覆盖）。

### 4.4 实施记录

阶段 1 的 UI-101～UI-116 已全部实施并提交（`b3c6198`）。与原方案不同或需要说明的地方：

| ID | 状态 | 实施说明 |
| --- | --- | --- |
| UI-101 | ✅ | 新增 `utils/keyboard.ts` 的 `isImeComposing()`，Composer、Git 提交快捷键、待发送消息编辑三处入口统一使用 |
| UI-102 | ✅ | `UiSelect` 打开时在 `window` 捕获阶段处理 Esc（阻止默认与冒泡，并把焦点还给触发器）；`App.vue` 全局 Esc 遇到 `defaultPrevented` 直接返回，且不再关闭设置窗口（由 `SettingsModal` 自己处理） |
| UI-103 | ✅ | 变基、中止合并/变基改为先弹 `UiDialog alert` 确认；普通合并仍直接执行 |
| UI-104 | ✅ | `focusRing` 改为 tone-12；生成脚本与 WPF `ThemeManager` 的 `FocusBrush` 同步改为按角色派生 |
| UI-105 | ✅ | 浅色 tone-11 调整为 `#6b6b6b` |
| UI-106 | ✅ | 新增 effect token `onOverlay`（`#f4f4f4`）→ `--color-on-overlay`，用于图片附件关闭按钮和拖放遮罩 |
| UI-107 | ✅ | 未新增画刷，按钮前景改用已有的 `TextInverseBrush` |
| UI-108 | ✅ | MCP 表单 8 个文本字段改为 `<label>` 包裹；下拉字段仍用 `div`，由 `UiSelect` 自身的 `aria-label` 提供名称 |
| UI-109 | ✅ | `UiSwitch` 有插槽文字时渲染为 `<label>`，并通过 `useId()` 绑定 `aria-labelledby` |
| UI-110 | ✅ | 信任徽章、对话记录、完全访问、Git 相关等文案纳入 `t()` 并补齐英文词条 |
| UI-111 | ✅ | 使用 `Intl.ListFormat(locale, { style: 'narrow' })` |
| UI-112 | ✅ | Vue 新增本地化的 `thinkingLevelLabel()`，`App.vue` 与 `SettingsModal` 共用；WPF 走 `DesktopLocalizer.Text` |
| UI-113 | ✅ | 托盘提示改为产品名 “Pi Companion”（产品名不翻译，无需在切换语言时更新） |
| UI-114 | ✅ | 语言选项固定显示 “简体中文” / “English” |
| UI-115 | ✅ | Bridge 超时显示已有的加载错误页（含超时秒数）；之后若 Bridge 仍就绪，会正常显示对话页 |
| UI-116 | ✅ | 待发送队列按钮改为“移除待发送消息”；Git 单文件按钮补充 `暂存 {路径}` / `取消暂存 {路径}`，符号 `aria-hidden` |

验证：`npm test`（47 个文件 / 276 个用例）、`npm run build`（含 `tokens:check` 与 `vue-tsc`）、`dotnet build`（0 警告 0 错误）、`dotnet test`（257 个用例）全部通过；设置预览页实测了 Esc 分层关闭、语言与推理等级文案、深浅主题焦点环颜色。

尚未覆盖：真实拼音输入法、WPF 桌面程序（Prompt Composer 按钮、托盘、Bridge 超时）未在运行中的桌面应用里手动验证。

---

## 5. 阶段 2：布局与窗口健壮性

目标：在最小窗口、窄屏、高缩放和多显示器条件下，任何控件都不被遮挡、裁切或推出屏幕。

### 5.1 任务清单

| ID | 级别 | 问题 | 位置 | 修复方案 |
| --- | --- | --- | --- | --- |
| UI-201 | P0 | **[实测]** 940px 宽度手动展开右侧栏后，对话区只剩 368px；顶栏路径、信任、技能、“收起右侧栏”、“更多”五个按钮越过对话区右边界（600px）被右侧栏覆盖，“收起右侧栏”实际点中的是右侧栏标签，Esc 也无效，用户无法退出该状态 | `App.vue:486-488, 830-843`（`inspectorAutoOpened` 绕过 600px 阈值）；`styles.css:31-45, 982`（网格列与 `.topbar`） | 剩余宽度不足时右侧栏改为覆盖式抽屉（遮罩、Esc 关闭、焦点陷阱、关闭后焦点归还）；或在空间不足时禁止展开并给出提示。`.topbar` 允许收缩，路径按钮 `min-width: 0` + 省略号 |
| UI-202 | P1 | **[实测]** 760px 以下侧栏变 64px 图标栏，任务项文字全部隐藏，只剩 47×22 空白块，无法分辨任务 | `styles.css:1772-1797` | 图标栏下改为首字母 / 状态图标 + `title` 提示；或在图标栏中隐藏任务列表，仅保留入口按钮 |
| UI-203 | P2 | **[源码]** 图标栏“新建任务”用 `:not(:focus) { font-size: 0 }` 隐藏文字，获焦后文字恢复原字号撑破 64px 栏宽 | `styles.css:1778` | 文字改用 `.ui-visually-hidden` |
| UI-204 | P1 | **[源码]** `.management-controls` 固定 `minmax(280px, 520px) 160px auto`，且由视口 `@media` 而非容器查询控制，侧栏较宽时主区溢出 | `styles.css:825, 1791` | 改为 `@container` 断点，移除 280px 硬下限 |
| UI-205 | P2 | **[源码]** 设置中 `.agent-model-inputs` 固定 360px，621～780px 窗口下挤压溢出 | `components/SettingsModal.vue:1657, 1922` | `width: min(360px, 100%)` |
| UI-206 | P1 | **[源码]** Prompt Composer `MinHeight="640"` 且 `ResizeMode="NoResize"`，1366×768 在 125%/150% 缩放下（逻辑高度约 512～614）底部按钮被裁切；自定义拖拽缩放无上限，可拖出屏幕 | `PromptComposer/PromptComposerWindow.xaml:7-8`；`PromptComposerWindow.xaml.cs:351-360` | 最小高度降到约 500 并按当前显示器工作区钳制；拖拽缩放限制在工作区内 |
| UI-207 | P1 | **[源码]** Composer 提示“Ctrl + Enter 开始任务”叠在输入框右下角，长文本会被遮挡；按钮显示 `↵` 且 `IsDefault="True"`，但输入框 `AcceptsReturn="True"`，回车实为换行，说法矛盾 | `PromptComposerWindow.xaml:380-393, 554-555` | 提示移到输入框外与按钮栏对齐；按钮统一标注 `Ctrl+Enter` |
| UI-208 | P1 | **[源码]** 超出容量的附件收进只读 “+N” 徽章，无法删除；若其中有不可用文件会阻塞提交 | `PromptComposerWindow.xaml.cs:739-782` | “+N” 改为可点击按钮，弹出完整可移除列表 |
| UI-209 | P1 | **[源码]** Monitor 固定 `Width=440 / Height=88 / NoResize`，大字号下标题可能纵向裁切；英文下结果计数徽章水平排列可能溢出；任务选择器定位刻意不钳制屏幕边界，Monitor 位于右上角时上方条目被推出屏幕 | `Monitor/MonitorWindow.xaml:5-8, 251, 486-514`；`MonitorWindow.xaml.cs:801-825` | 折叠态改 `SizeToContent="Height"` + `MinHeight`；计数改 `WrapPanel`；任务选择器钳制到当前显示器 `WorkArea` |
| UI-210 | P2 | **[源码]** 确认弹窗三按钮水平 `StackPanel`，英文文案下可能裁切 | `PromptComposerWindow.xaml:628-647` | 改为 `WrapPanel` 或允许按钮换行 |
| UI-211 | P2 | **[源码]** 窗口位置恢复在窗口未显示时退回主屏工作区，跨不同 DPI 显示器换算可能落错屏 | `Shell/WindowPlacementService.cs:160-215` | 按目标显示器的 DPI 换算，或以物理像素保存/恢复 |
| UI-212 | P2 | **[实测/源码]** 多处截断文本没有提示全文：定时任务列表在 1100px 下“最近结果”“频率”被截断；模型名、Provider 名、MCP 服务名、数据目录、Composer 中的信任路径与工作目录等 | `components/ScheduledTaskRow.vue:103-111`；`ContextSessionPanel.vue:77`；`McpSettings.vue:245-246`；`SettingsModal.vue:1205, 1409-1410`；`PromptComposerWindow.xaml:73, 550, 622` | 统一补 `title` / `ToolTip`；WPF 的 `ValidationText` 允许换行 |
| UI-213 | P2 | **[实测]** 提示消息（toast）固定在右上角，会盖住顶栏右侧的按钮 | `App.vue` toast 区域；`styles.css` `.app-toast-stack` | 下移到顶栏下方，或改到右下角，避开操作区 |
| UI-214 | P3 | **[源码]** 主窗口 `MinWidth="940"`，不利于 1080p@125% 半屏分屏（约 768 逻辑像素） | `MainWindow.xaml:8` | UI-201、UI-202 完成后评估降到约 760，依赖已有的图标栏与抽屉模式 |

### 5.2 验收标准

- 在 940×520、760×600、640×600 三个尺寸下，展开或收起任意侧栏后，顶栏按钮全部可见可点，且始终能收起右侧栏。
- 图标栏模式下每个任务项可辨识（图标或提示文字）。
- Prompt Composer 在 1366×768@150% 下完整显示，拖拽不超出工作区。
- Monitor 在屏幕四角时任务选择器完整可见。

### 5.3 自动化护栏

- `responsive-layout.acceptance.test.ts` 增加：给定视口宽度、侧栏宽度、右侧栏展开状态时，对话区宽度不低于下限，或右侧栏进入抽屉模式。
- `WindowPlacementCalculatorTests.cs` 增加跨 DPI 显示器与任务选择器钳制用例。

### 5.4 实施记录

阶段 2 的 UI-201～UI-214 已全部实施（批次 A Vue 侧已提交，批次 B WPF 侧待提交）：

| ID | 状态 | 实施说明 |
| --- | --- | --- |
| UI-201 | ✅ | 抽取 `utils/responsiveLayout.ts` 的 `resolveWorkspaceLayout()`；当可用对话区不足 600px（含 940px / 760px / 640px 或宽侧栏场景）时，`WorkspaceInspector` 经 `UiDialog` 切换为右侧覆盖式抽屉（含遮罩、Esc、焦点陷阱、焦点归还与关闭按钮），主网格保留对话区宽度；顶栏 `.topbar`、`.location-path` 与 `.workspace-location-menu` 补齐 `min-width: 0` 与 `max-width: min(560px, 100%)` |
| UI-202 | ✅ | `WorkspaceSidebar` 接入 `iconRail` 模式（≤760px）：任务项渲染首字 + 状态指示点徽章（`.history-rail-badge`）与 `title` 提示，单列表与按工作区分组模式均生效 |
| UI-203 | ✅ | 移除 `.new-task:not(:focus) { font-size: 0 }` 与导航 `font-size: 0` 做法，改为 `.ui-visually-hidden`（兼 CSS 媒体查询兜底），获焦不再撑破 64px 栏宽 |
| UI-204 | ✅ | `.management-controls` 移除 280px 硬下限，响应断点迁入 `@container (max-width: 740px)` / `@container (max-width: 500px)` 并清除旧的视口 `@media` 覆盖 |
| UI-205 | ✅ | `SettingsModal.vue` 中 `.agent-model-inputs` 改为 `width: min(360px, 100%)` 并支持收缩，700px 以下 `.agent-model-row` 纵向堆叠 |
| UI-206 | ✅ | `PromptComposerWindow` 最小尺寸降至 `540×480`（默认 `580×600`），打开时按当前显示器工作区动态钳制最小宽高；拖拽缩放改由 `WindowPlacementService.ClampResizeToWorkArea()` 限制在工作区内 |
| UI-207 | ✅ | 移除叠加在 `PromptTextBox` 右下角的快捷键提示，移至底部按钮栏左侧（无校验错误时显示）；主按钮移除 `IsDefault="True"` 并统一文案为 `开始任务  Ctrl+Enter` / `Start task  Ctrl+Enter` |
| UI-208 | ✅ | 超出容量的 `+N` 徽章改为可点击按钮 `AttachmentOverflowButton`，弹出 `AttachmentOverflowPopup` 展示全部附件（含不可用标记与逐项移除按钮），支持 Esc 关闭 |
| UI-209 | ✅ | `MonitorWindow` 折叠态改 `SizeToContent="Height"` + `MinHeight="88"`；结果计数 `ResultActivityCounts` 改为 `WrapPanel`；任务选择器改由 `WindowPlacementService.PositionPopupWithinWorkArea()` 与 `WindowPlacementCalculator.PlacePopupAlignedToTarget()` 钳制在当前显示器 `WorkArea` 内 |
| UI-210 | ✅ | `PromptComposerWindow` 的工作区信任与完全访问确认弹窗按钮栏均改为 `WrapPanel`，弹窗卡片改 `MaxWidth` + `Margin` 防英文截断 |
| UI-211 | ✅ | `WindowPlacementState` 新增向后兼容的 `IsPhysicalPixels` 标记，`Capture()` 以物理像素保存正常位置，`Restore()` 通过 Win32 `MonitorFromPoint` + `GetDpiForMonitor` + `WindowPlacementCalculator.ResolveRestoredBounds()` 跨不同 DPI 显示器还原并钳制 |
| UI-212 | ✅ | Vue 侧（`ScheduledTaskRow`、`ContextSessionPanel`、`McpSettings`、`SettingsModal`）与 WPF 侧（`PromptComposerWindow` 工作目录/信任路径、`MonitorWindow` 目录文本）均补 `title` / `ToolTip`；`ValidationText` 开启 `TextWrapping="Wrap"` |
| UI-213 | ✅ | `.app-toast-stack` 下移至 `top: 68px; right: 16px` 避开 56px 顶栏操作区，且容器设为 `pointer-events: none`、单条 toast 为 `pointer-events: auto` |
| UI-214 | ✅ | `MainWindow.xaml` 将 `MinWidth` 从 `940` 降至 `760`，支持 1080p@125% 半屏分屏 |

---

## 6. 阶段 3：键盘操作与辅助技术

目标：所有主流程可纯键盘完成，读屏能读出控件名称、当前状态与重要变化。

### 6.1 WPF 桌面壳

| ID | 级别 | 问题 | 位置 | 修复方案 |
| --- | --- | --- | --- | --- |
| UI-301 | P0 | **[源码]** Monitor 的拒绝、允许一次、回答、取消、发送新一轮、打开任务、展开/收起等按钮均为 `Focusable="False"`，窗口激活时还主动清除焦点；权限审批无法用键盘完成 | `Monitor/MonitorWindow.xaml:124, 172, 392-449, 667, 675`；`MonitorWindow.xaml.cs:1305-1311` | 移除 `Focusable="False"`；激活时不再无条件 `ClearInputFocus()`（可保留鼠标路由场景）；增加 Esc 收起面板 |
| UI-302 | P0 | **[源码]** “完全访问”确认层显示时吞掉除 Esc 外所有按键，且未设置初始焦点与 Tab 循环 | `PromptComposerWindow.xaml.cs:576-585`；`PromptComposerWindow.xaml:652-715` | 打开时聚焦“取消”，设置 `KeyboardNavigation.TabNavigation="Cycle"`，只拦截 Esc |
| UI-303 | P1 | **[源码]** 模型下拉选项 `Focusable="False"`，焦点被拉回搜索框，键盘无法选择过滤结果 | `PromptComposerWindow.xaml:484-489`；`PromptComposerWindow.xaml.cs:1021-1043` | 搜索框内支持 Up / Down / Enter 切换并选中 |
| UI-304 | P1 | **[源码]** `ComboBox` 与 `MonitorTitleSelectorButton` 没有焦点视觉 | `App.xaml:167-320`；`MonitorWindow.xaml:85-117` | 套用 `RoundedFocusVisual` 或 `IsKeyboardFocusWithin` 边框 |
| UI-305 | P1 | **[源码]** 多个 `TextBox` / `ComboBox` / `Thumb` 无 `AutomationProperties.Name`；校验错误与 Monitor 状态变化无 `LiveSetting` | `PromptComposerWindow.xaml:250, 380, 472, 516, 528, 550, 559`；`MonitorWindow.xaml:251, 341, 386, 420, 441, 478, 591` | 补 `Name` / `LabeledBy`；`ValidationText` 设 `Assertive`，`HeaderStatus` 等设 `Polite`，变化时触发自动化事件 |
| UI-306 | P1 | **[源码]** Monitor 出错时 `ShowInlineError` 直接覆盖权限说明或任务总结正文；审批、发送按钮在异步请求期间不禁用，双击会重复提交；“已复制”不复位 | `MonitorWindow.xaml.cs:1406-1422, 1485-1530, 1583-1598` | 独立错误提示条；请求期间禁用按钮；复制提示 2 秒后复位 |
| UI-307 | P1 | **[源码]** Monitor 右键菜单“退出”紧挨“隐藏”，无分隔线，有运行中任务也不确认 | `MonitorWindow.xaml:75-80` | 加分隔线；有运行中任务时确认 |
| UI-308 | P2 | **[源码]** 运行中切换语言后，`MainWindow` 标题/加载页与控件 `AutomationProperties.Name` 不刷新；英文附件提示未处理单数 | `Localization/DesktopLocalizer.cs`；`PromptComposerWindow.xaml.cs:776` | `ApplyCurrent` 支持自动化名称；`MainWindow` 增加 `RefreshLocalization()`；修正单复数 |
| UI-309 | P2 | **[源码]** 其余硬编码中文：模型搜索占位“搜索模型或 Provider”、Monitor 任务切换提示、部分桥接错误消息 | `App.xaml:276`；`MonitorWindow.xaml:93, 239, 391`；`MainWindow.xaml:66`；`MainWindow.xaml.cs:86, 200`；`MonitorWindow.xaml.cs:37, 1399, 1402, 1540-1541` | 迁入 `DesktopLocalizer` |
| UI-310 | P2 | **[源码]** Prompt Composer 打开方式不同时草稿处理不一致（`ShowNearCursor` 保留、`ShowActivation` 清空）；提交等待期间无加载指示 | `PromptComposerWindow.xaml.cs:105-121, 289-296` | 统一草稿策略；等待时显示 spinner 与文字 |

### 6.2 Vue Agent Chat

| ID | 级别 | 问题 | 位置 | 修复方案 |
| --- | --- | --- | --- | --- |
| UI-321 | P1 | **[源码]** `UiSelect` 声明了 `listbox` / `option` 角色但不支持方向键、Home / End、Enter，缺 `aria-controls` / `aria-activedescendant`，关闭后焦点不归还触发器 | `components/ui/UiSelect.vue:86-88, 160-207` | 改用 reka-ui `Select` / `Combobox`（项目已依赖），保留现有视觉 |
| UI-322 | P1 | **[源码]** 任务右键菜单、文件树右键菜单、管理页 `<details>` 菜单：打开时焦点不进入菜单，无方向键，部分 Esc 无效 | `components/TaskManagementOverlays.vue:30-52`；`WorkspaceInspector.vue:655-666`；`TaskManagementView.vue:425-458` | 统一改用基于 reka-ui 的 `UiMenu` / `ContextMenu` |
| UI-323 | P1 | **[源码]** 侧栏任务的重命名、移入回收站只能右键；文件树“在资源管理器中显示”只能右键；待发送队列只能鼠标拖动排序 | `components/WorkspaceSidebar.vue:355, 444, 520`；`WorkspaceInspector.vue:579`；`ComposerPanel.vue:371-379` | 支持 `ContextMenu` 键 / `Shift+F10`，或聚焦时显示“更多”按钮；队列拖拽手柄支持方向键或提供上移/下移 |
| UI-324 | P1 | **[源码]** 任务悬浮卡只响应 `pointerenter`，键盘无法触发，也不能 Esc 关闭（WCAG 1.4.13） | `components/WorkspaceSidebar.vue:351-354, 440-443, 516-519` | 增加 `focus` / `blur` 触发与 Esc 关闭 |
| UI-325 | P2 | **[源码]** Git 分支选择器打开后焦点在搜索框，Esc 只绑在触发按钮上，无法关闭；无列表语义 | `components/WorkspaceGitPanel.vue:280-320` | Esc 处理移到菜单容器并归还焦点；补 `listbox` / `option` 与方向键，或复用 `UiSelect` 可搜索模式 |
| UI-326 | P2 | **[源码]** 设置导航、Git、右侧栏标签、侧栏当前任务只用 CSS 类表达选中；`SkillsView` 的 tab 缺 roving tabindex、方向键、`tabpanel` | `SettingsModal.vue:934-959`；`WorkspaceGitPanel.vue:341-347`；`WorkspaceSidebar.vue:327-342, 434-455`；`SkillsView.vue:511-533` | 导航用 `aria-current`；标签页补齐 `tablist` / `tab` / `tabpanel`、`aria-controls`、左右键 |
| UI-327 | P2 | **[源码]** 文件树无 `tree` / `treeitem` 语义，需逐行 Tab | `components/WorkspaceInspector.vue:556-611` | 补 `role="tree"`、`aria-level`、roving tabindex 与方向键展开/折叠 |
| UI-328 | P2 | **[源码]** 技能卸载结果、Git 提交信息生成错误、冲突警示等不播报；对话完成不播报 | `SkillManagementModal.vue:227-232`；`WorkspaceGitPanel.vue:454-471`；`ConversationRun.vue:464-469` | 错误 `role="alert"`，状态 `role="status"`；对话在单条回复完成时节流播报 |
| UI-329 | P2 | **[源码]** 搜索框只有 placeholder（`<label>` 内仅有 `aria-hidden` 图标）；自定义 Provider 校验失败未设置 `aria-invalid` / `aria-describedby` | `WorkspaceInspector.vue:507-510`；`WorkspaceGitPanel.vue:299-302, 330, 440-449`；`ComposerPanel.vue:476`；`SettingsModal.vue:1218-1284` | 补 `aria-label`；出错字段绑定 `aria-invalid` 与错误元素 `id`，必填项 `aria-required` |
| UI-330 | P2 | **[源码]** 35 处 `outline: 0` 覆盖零特异性全局焦点环；`.git-branch-search input` 与技能管理搜索框获焦后完全无可见变化；8 个搜索容器只改 1px 边框颜色 | `styles.css:26-29, 121-123, 141, 215, 841-843, 937-939, 1506, 1531`；`McpSettings.vue:332-333`；`SettingsModal.vue:1555-1858`；`SkillManagementModal.vue:323` | 移除无条件 `outline: 0`；搜索包装容器统一 `:focus-within` 使用 2px 焦点环 token |
| UI-331 | P2 | **[实测/源码]** 侧栏拖拽条获焦时 `outline: none`，只靠一条 2px 灰线；多种行/卡片/标签只有 `:hover` 没有 `:focus-visible` 对等态 | `styles.css:69-90, 112, 392, 523, 954, 1109, 1511, 1724`；`SkillsView.vue:1081`；`SettingsModal.vue:1579, 1716, 1863`；`McpSettings.vue:353` | 成对补齐 `:focus-visible` / `:focus-within`；Git 行内操作补 `.git-change-file:focus-within .git-change-action { opacity: 1 }` |
| UI-332 | P3 | **[源码]** `UiDialog` 无描述时仍渲染空 `DialogDescription`；编辑弹窗 `Ctrl+Enter` 快捷键无可见提示 | `components/ui/UiDialog.vue:73-75`；`LocalMessageEditorDialog.vue:65-71` | 条件渲染描述；按钮旁统一提示快捷键 |
| UI-333 | P2 | **[源码]** 重命名、删除确认、模板/定时任务保存提交后立即关闭，桥接失败时草稿丢失；侧栏加载中直接显示空文案；模板与定时任务页缺加载失败态 | `WorkspaceSidebar.vue:433-456`；`TaskManagementOverlays.vue:67, 84`；`TaskTemplatesView.vue`；`ScheduledTasksView.vue` | 提交时进入 pending 并禁用按钮，宿主确认成功后再关闭；补加载态与错误 + 重试 |

### 6.3 验收标准

- 仅用键盘可完成：新建任务、切换任务、重命名/删除任务、选择模型与推理等级、在 Monitor 中审批权限、在 Composer 中启用完全访问、Git 暂存与提交。
- 用 Windows 讲述人（Narrator）抽查：Monitor 审批按钮、Composer 表单、设置表单、文件树均能读出名称和状态；错误出现时会被播报。
- 每个可交互元素获焦时都有 2px 焦点环或等效的明显指示。

### 6.4 自动化护栏

- 扩展 `ui-component-boundaries.acceptance.test.ts`：禁止业务组件中出现 `outline: 0` / `outline: none`（允许清单除外）；禁止 `role="menu"` / `role="listbox"` 出现在 `components/ui` 之外。
- `UiSelect`、菜单、标签页各增加键盘导航单测。

### 6.5 实施记录

阶段 3 的 WPF 桌面壳（UI-301～UI-310）与 Vue Agent Chat（UI-321～UI-333 及 6.4 护栏）已全部实施：

| ID | 状态 | 实施说明 |
| --- | --- | --- |
| UI-301 | ✅ | 移除 `MonitorWindow.xaml` 所有操作按钮（含 `MonitorIconButton`、审批/回答/选择/复制/发送/打开任务按钮）上的 `Focusable="False"`；`OnActivated` 不再无条件 `ClearInputFocus()`；新增 `OnMonitorPreviewKeyDown` 支持 Esc 逐级关闭浮层并收起面板；键盘聚焦期间阻止自动收起 |
| UI-302 | ✅ | `PromptComposerWindow` 的 `FullAccessConfirmationOverlay` 增加 `KeyboardNavigation.TabNavigation="Cycle"` 与按钮命名，打开时自动聚焦 `FullAccessCancelButton`；`OnPreviewKeyDown` 仅拦截 Esc，不再吞掉 Tab/Enter/Space |
| UI-303 | ✅ | `PromptComposerWindow` 模型搜索框支持 `Up` / `Down` 切换过滤结果、`Enter` 确认选中并关闭、`Esc` 还原打开前选中模型并归还焦点；过滤后自动高亮首个匹配项 |
| UI-304 | ✅ | `App.xaml` 全局 `ComboBox` 补齐 `FocusVisualStyle="{StaticResource RoundedFocusVisual}"` 与 `IsKeyboardFocusWithin` / `IsDropDownOpen` 焦点边框；`MonitorTitleSelectorButton` 补齐 `RoundedFocusVisual` 与 `IsKeyboardFocused` 背景反馈 |
| UI-305 | ✅ | 为 `PromptComposerWindow`、`MonitorWindow` 与 `PopupSearchBox` 的所有输入框、下拉框、列表、调整手柄补齐 `AutomationProperties.Name` / `LabeledBy`；新增 `AutomationAnnouncement.NotifyLiveRegion()`，为 `ValidationText`、`HeaderStatus`、`ActivityStatusText`、`InteractionTitle`、`MonitorErrorText`、`StartPendingText` 设置 `LiveSetting` 并在变化时触发 `LiveRegionChanged` |
| UI-306 | ✅ | `MonitorWindow` 新增独立错误条 `MonitorErrorBanner`（可手动关闭、切换任务或下次操作时自动清理），不再覆盖权限详情或任务总结；审批/回答与继续任务请求期间禁用相关按钮与输入框防重复提交；“已复制”状态 2 秒后自动复位为“复制详情” |
| UI-307 | ✅ | `MonitorContextMenu` 在“隐藏任务监视器”与“退出 Pi Companion”之间增加主题化 `<Separator />`；`OnExitClick` 在存在运行中任务时弹窗确认后才退出 |
| UI-308 | ✅ | `DesktopLocalizer` 扩展支持本地化 `AutomationProperties.Name` 并遍历 `Popup.Child` 与 `ContextMenu`；`MainWindow` 新增 `RefreshLocalization()` 并接入 `DesktopShell.ApplySettings`；确认单复数英文提示已生效 |
| UI-309 | ✅ | 补齐模型搜索占位、Monitor 任务切换提示、复制错误信息、错误提示条、回答“其他…”选项显示（保持协议匹配）与桥接/回退文案到 `DesktopLocalizer` |
| UI-310 | ✅ | `PromptComposerWindow` 通过统一 `PrepareForShow()` 统一 `ShowNearCursor` 与 `ShowActivation` 的草稿清理策略，并在提交/转到对话后清空草稿；提交等待期间展示 `StartPendingIndicator` 加载动画与文字 |
| UI-321 | ✅ | `UiSelect.vue` 补齐完整 WAI-ARIA 1.2 键盘交互（`ArrowUp`/`ArrowDown`/`Home`/`End`/`Enter`/`Space`/`Escape`/首字检索）、`aria-controls`、`aria-activedescendant`、可搜索 `combobox` 键盘导航、选项高亮态及关闭后焦点归还触发器 |
| UI-322 | ✅ | 新增基于 reka-ui `DropdownMenu` 的 `UiFloatingMenu` 与 `UiListbox`；任务右键菜单（`TaskManagementOverlays`）、文件树右键菜单（`WorkspaceInspector`）与全部任务页工作区菜单（`TaskManagementView`）全部迁移到 `UiFloatingMenu` / `UiMenu` |
| UI-323 | ✅ | 侧栏任务、全部任务行与文件树行均支持 `ContextMenu` / `Shift+F10` 键盘打开上下文菜单并归还焦点；本地待发送队列拖拽手柄支持 `ArrowUp` / `ArrowDown` 键盘调序 |
| UI-324 | ✅ | `WorkspaceSidebar` 任务与工作区悬浮卡补齐 `focus` / `blur` 触发及全局 `Escape` 立即关闭（满足 WCAG 1.4.13） |
| UI-325 | ✅ | `WorkspaceGitPanel` 分支选择器将 `Escape` 移至容器级并归还焦点至触发器，经 `UiListbox` 补齐 `combobox`/`listbox`/`option` 语义与方向键/Enter 选择 |
| UI-326 | ✅ | 设置导航与侧栏任务补 `aria-current="page"`；右侧栏、Git 面板与自定义模块（`SkillsView`）标签页补齐 `tablist`/`tab`/`tabpanel`、`aria-controls`、roving tabindex 与左右/Home/End 方向键切换 |
| UI-327 | ✅ | `WorkspaceInspector` 文件树补齐 `role="tree"`、`role="treeitem"`、`aria-level`、roving tabindex 与 `ArrowUp`/`ArrowDown`/`ArrowLeft`/`ArrowRight`/`Home`/`End` 展开折叠导航 |
| UI-328 | ✅ | `SkillManagementModal` 卸载/信任结果、`WorkspaceGitPanel` 错误/冲突警示与状态补齐 `role="alert"` / `role="status"`；`ConversationRun` 在单轮运行结束时通过隐藏 live region 播报完成/失败/停止状态 |
| UI-329 | ✅ | 为文件搜索、Git 分支搜索/新建/提交信息、Composer 输入框补齐 `aria-label`；自定义 Provider 表单补齐 `aria-required`、`aria-invalid` 与 `aria-describedby="custom-provider-error"` |
| UI-330 | ✅ | 移除业务组件与 `styles.css` 全部无条件 `outline: 0` / `outline: none`，搜索框包装容器统一 `:focus-within` 2px 焦点环 |
| UI-331 | ✅ | 侧栏拖拽条补齐 2px 焦点环与高亮指示线；成对补齐按钮、列表行、标签页的 `:focus-visible` / `:focus-within` 态，并增加 `.git-change-file:focus-within .git-change-action { opacity: 1 }` |
| UI-332 | ✅ | `UiDialog` 仅在传入 `description` 时渲染 `DialogDescription`；`LocalMessageEditorDialog` 底部补齐 `Ctrl + Enter 确认` 快捷键提示 |
| UI-333 | ✅ | 任务重命名、删除确认、模板保存与定时任务保存改为提交时进入 pending 并禁用按钮、等待宿主确认后关闭（失败时保留草稿并展示内联错误）；侧栏单列表模式补齐加载骨架屏；模板与定时任务页补齐加载失败与重试状态 |
| 6.4 护栏 | ✅ | 扩展 `ui-component-boundaries.acceptance.test.ts` 禁止业务组件/样式出现 `outline: 0`/`outline: none` 与业务组件出现 `role="menu"`/`role="listbox"`；新增 `UiSelect.acceptance.test.ts` 覆盖下拉、弹窗描述、标签页与 Git 分支选择器键盘单测 |

---

## 7. 阶段 4：设计系统收敛与主题完善

目标：让 token 真正成为唯一维护入口，降低浅色主题与后续改版的维护成本。本阶段可拆成多个小 PR 按模块推进。

### 7.1 任务清单

| ID | 级别 | 问题 | 现状数据 | 修复方案 |
| --- | --- | --- | --- | --- |
| UI-401 | P2 | 间距 token 几乎未使用 | `var(--space-*)` 全项目仅 4 处（均在 `ui-components.css`）；非零 px 间距中 814 / 1245（65%）不在 4px 网格，高频值 7px(126)、10px(104)、5px(95)、6px(91)、9px(75) | 按模块迁移到 `--space-*`；引入 stylelint 禁止新增非标值 |
| UI-402 | P2 | 圆角偏离刻度 | 仅 10 处用 `var(--radius-*)`；140 处偏离：7px(56)、5px(44)、999px(24)、9px(8，含 `.surface-card`)、99px(6)、14px(2) | 收敛到 `--radius-xs..xl` 与 `--radius-round` |
| UI-403 | P2 | z-index 体系混乱 | token 之外 `styles.css:15-19` 私自扩出 1300～2400 五层；另有 23 处硬编码；技能弹窗遮罩（80～100）低于文件右键菜单（120）；`.dialog-backdrop` 1200 与 toast 同级 | 在 `design-tokens.json` 声明完整层级表并生成；清除硬编码（局部堆叠上下文中的 0/1/2 除外） |
| UI-404 | P2 | 直接引用原始灰阶 | `--color-tone-N` 共 478 处：`SettingsModal.vue` 195、`styles.css` 134、`SkillsView.vue` 93、`SkillManagementModal.vue` 33 | 补少量语义角色（如 `bgInput`、`borderMuted`、`bgPopover`），优先重构上述三个文件 |
| UI-405 | P2 | 浅色阴影与滤镜 | 27 处 `box-shadow` 复用近黑遮罩色；`UiSelect.vue:247` 无条件 `filter: invert(.6)`；`SkillsView.vue:1092` 无条件 `brightness(1.08)` | 浅色主题单独定义 `--shadow-*`（约 8%～22% 黑）；移除滤镜改用语义色 |
| UI-406 | P2 | 高对比度模式未适配 | Vue 无 `forced-colors` / `prefers-contrast` 规则；WPF 无 `SystemParameters.HighContrast` / `SystemColors` 使用 | Vue 增加 `@media (forced-colors: active)` 基础规则（边框、选中态、焦点用 `Highlight`）；`ThemeManager` 检测并监听高对比度，映射到 `SystemColors` |
| UI-407 | P2 | 中文字体与字重 | 字体栈无中文字体，等宽字体回退可能落到宋体；`--font-weight-medium: 550` 被引用 34 次，配合 `font-synthesis: none`，中文字体只有 400/700，半粗与正文看不出区别 | sans / mono 补 `"Microsoft YaHei UI"` 等回退；评估 medium 改为 600 或放开 `font-synthesis-weight` |
| UI-408 | P3 | 中文字距与行高 | 至少 8 处 `letter-spacing` 作用于中文（如 `.section-label .08em`），`.empty-state h1` 对中文用负字距；`:root` 无默认行高，14 处硬编码行高 | 大字距与 `uppercase` 仅在 `:lang(en)` 下启用；`:root` 设 `line-height: var(--line-height-body)` |
| UI-409 | P3 | 加载动效节奏 | `ui-spin` 使用 `--motion-duration-slow`（240ms 一圈，过快）；局部又硬编码 700ms / 900ms | 新增 `motion.spin`（约 750ms）与 `motion.pulse` token 并统一替换 |
| UI-410 | P3 | `styles.css` 可维护性 | 153 KB、0 行注释、157 行超过 200 字符；7 个死类（`.history-controls`、`.history-search`、`.skill-origins`、`.skill-origin`、`.feature-placeholder-content`、`.feature-placeholder-icon`、`.text-button`）与 2 个死变量（`--font-caption`、`--font-secondary`）；9 组重复选择器；4 处补丁性 `!important` | 先删死代码、合并重复块，再按 layout / sidebar / inspector / chat / markdown / dialogs / management 拆分文件 |
| UI-411 | P3 | WPF token 未使用与样式重复 | 已生成的间距、圆角 token 几乎未用（存在 7/9/11/13/14/18 间距、5/7/9/13/14/17/18/20 圆角、32/36 控件高）；`DesignTokens.xaml` 缺动效时长；技能补全 Popup、圆角输入框、确认卡片在 Monitor 与 Composer 中重复约 60 行 | 生成 `Thickness` 与 `Duration` 资源；共享模板移入 `App.xaml` |
| UI-412 | P2 | WPF 主题切换不同步 | `DropShadowEffect` 用 `StaticResource` 阴影色；Monitor 用一次性 `FindResource` 且不订阅 `ThemeChanged`；DWM 标题栏颜色硬编码（`MainWindow.xaml.cs:161-163`）；`ColorDesignTokens.IconSurface/IconForeground` 固定取深色 | 改用 `SetResourceReference` 并在 `ThemeChanged` 时刷新；DWM 颜色从 `GeneratedDesignTokens.For(theme)` 计算 |
| UI-413 | P3 | WPF 动效 | 时长 140 / 220 / 360 / 440 / 520ms 不在 120/180/240 刻度；主窗口动画受 `Monitor.AnimationsEnabled` 控制（语义错位）；箭头旋转与 Popup 淡入不受系统动画开关影响；运行中关闭系统动画时无限循环的状态动画不会停止 | 对齐 token；动画开关提升为全局设置；订阅 `SystemParameters.StaticPropertyChanged` 即时启停 |
| UI-414 | P3 | 杂项 | 无 `::selection` 定制；滚动条可视宽度仅 4px；禁用态光标混用 `default`(42) 与 `not-allowed`(8) | 定义主题化选区色；滚动条放宽到约 10px；统一禁用光标为 `default` |
| UI-415 | P3 | 本地化细节 | 字符串拼接（如 `t('导入') + 数量`）、搜索硬编码 `toLocaleLowerCase('zh-CN')`、Git 日期用系统语言、`'detached'` / `Session` / `US$` 未本地化 | 参数化词条；日期与货币使用当前 `locale` 的 `Intl` 格式化 |

### 7.2 验收标准

- `styles.css` 与 scoped 样式中：非 token 圆角为 0；z-index 仅来自 token 或局部 0/1/2；`--color-tone-N` 直接引用降到 50 处以下（仅限确有必要的装饰）。
- Windows 高对比度主题下，按钮、选中项、焦点和状态点均有可见边界。
- 浅色主题弹窗、菜单阴影与深色观感一致，不显得发黑。

### 7.3 自动化护栏

- 引入 stylelint：`declaration-property-value-allowed-list` 约束 `border-radius`、`z-index`、`transition-duration`；`selector-max-specificity` 与禁用 `!important`（白名单除外）。
- `build.ps1` 中把 stylelint 与现有 token `--check` 并列执行。

### 7.4 实施记录

阶段 4（批次 A、批次 B、批次 C：UI-401～UI-415 及 7.3 护栏）已全部实施：

| ID | 状态 | 实施说明 |
| --- | --- | --- |
| Token 源扩展 | ✅ | 在 `design/design-tokens.json` 与 `scripts/generate-design-tokens.mjs` 中补齐中文字体回退与 `medium: 600`（UI-407）、完整 `zIndices` 层级表（UI-403）、扩展语义色角色（UI-404）、深浅主题独立 `--shadow-*` 与 WPF `ShadowOpacity`（UI-405）、`motionDurations.spin`（750ms）与 `pulse`（1600ms）（UI-409）、选区色 `selectionBg`（UI-414），并生成 WPF `Thickness` 与 `Duration` 资源及 C# `GeneratedDesignTokens.Motion*` 常量 |
| UI-401 | ✅ | 将 Vue 全局与组件样式中 1,164 处非零间距（`gap` / `padding` / `margin`）统一收敛至 4px 网格 `--space-*` token（仅保留 `0`/`1px`/`2px` 微调与 `clamp`/`calc` 动态表达式），并通过 `scripts/lint-styles.mjs` 防止新增非标间距 |
| UI-402 | ✅ | 将 Vue 全局与组件样式中 250 处 `border-radius` 全部收敛至 `--radius-xs..xl` 与 `--radius-round`（0 处非 token 圆角） |
| UI-403 | ✅ | 移除 `styles.css` 私有 `--z-index-*` 声明，全量改用 `component-tokens.css` 生成的层级 token；清除 `styles.css`、`SettingsModal`、`SkillManagementModal`、`SkillsView` 全部硬编码 `z-index`（局部堆叠上下文 `0`/`1`/`2` 除外），技能弹窗与确认层正确置于右键菜单之上 |
| UI-404 | ✅ | 将 Vue 样式与组件内全部 447 处 `--color-tone-N` 原始灰阶引用迁移为语境匹配的语义色角色（`--color-bg-*`、`--color-border-*`、`--color-text-*`、`--color-accent*`），实现 0 处直接灰阶引用 |
| UI-405 | ✅ | 移除 `styles.css` 私有 `--shadow-*` 声明与全部复用 `--color-overlay*` 的手写阴影，统一使用深浅主题独立生成的 `--shadow-popover-subtle` / `--shadow-popover` / `--shadow-dialog` / `--shadow-toast`；移除 `UiSelect`、`styles.css` 的 `filter: invert(.6)` 与 `SkillsView` 的 `filter: brightness(1.08)`，改用语义警告强调色 |
| UI-406 | ✅ | WPF：`ThemeManager` 监听 `SystemParameters.StaticPropertyChanged`（`HighContrast`）并映射到 `SystemColors`、关闭高对比度阴影，`MainWindow` 交还 DWM 默认色；Vue：在 `ui-components.css` 与 `styles/responsive.css` 补齐 `@media (forced-colors: active)` 高对比度边框、选中态、开关、状态点与 `Highlight` 焦点环规则 |
| UI-407 | ✅ | `sans` / `mono` 字体栈补齐 `"Microsoft YaHei UI"` / `"PingFang SC"` 中文回退，`--font-weight-medium` 调整为 `600`，`styles/layout.css` 将 `font-synthesis: none` 调整为 `font-synthesis: weight` |
| UI-408 | ✅ | 在 `:root` 声明 `line-height: var(--line-height-body)`，并将 21 处硬编码行高收敛为 `--line-height-*` token；将中文标题与小节标签的大字距、`uppercase` 及负字距限定到 `:lang(en)` 下生效 |
| UI-409 | ✅ | 将 `ui-components.css`（`.ui-spinner` / `.ui-button-spinner`）、`ContextSessionPanel`、`SettingsModal` 的旋转动效统一迁移至 `var(--motion-duration-spin)`（750ms），`styles/inspector.css` 文件树加载脉冲迁移至 `var(--motion-duration-pulse)`（1600ms） |
| UI-410 | ✅ | 删除 `styles.css` 全部 7 个死类与 2 个死变量、合并重复选择器、消除全部 4 处补丁性 `!important` 与 2 处硬编码 `120ms` 过渡；按 UI 领域拆分为 `src/styles/` 下 10 个带注释的模块文件（`layout`、`inspector`、`sidebar`、`dialogs`、`management`、`chat`、`markdown`、`chat-run-and-composer`、`templates-and-schedules`、`responsive`），`styles.css` 保留为统一入口 barrel |
| UI-411 | ✅ | 为 `DesignTokens.xaml` 生成 `SpacingThickness*`、`Padding*`、`Margin*` 与 `MotionDuration*` 资源；将 `RoundedGrowingTextBox`、`SkillSuggestionPopupBorderStyle`/`SkillSuggestionListStyle`/`SkillSuggestionItemTemplate`、`ConfirmationOverlayBorderStyle`/`ConfirmationCardBorderStyle` 共享模板迁入 `App.xaml`；将 `App.xaml`、`MainWindow.xaml`、`MonitorWindow.xaml`、`PromptComposerWindow.xaml` 的非标圆角/间距/控件高收敛至 token |
| UI-412 | ✅ | `ThemeManager` 动态维护冻结的 `TooltipShadowEffect`/`PopupShadowEffect`/`CardShadowEffect`/`DialogShadowEffect` 资源，清除 XAML 全部 `Color="{StaticResource ColorShadow}"`；`MonitorWindow` 结果卡与状态点改为 `SetResourceReference` 并在 `ThemeChanged` 时刷新任务选择器与图标；`MainWindow` DWM 标题栏颜色改为经 `ColorDesignTokens` 从 `GeneratedDesignTokens.For(theme)` 计算；`ColorDesignTokens.IconSurface`/`IconForeground` 与 `PiAppIcon`/`TrayIconService` 改为按当前主题动态刷新 |
| UI-413 | ✅ | 新增 `DesktopMotionPreferences` 统一聚合全局动画开关与 `SystemParameters.ClientAreaAnimation` 并订阅 `SystemParameters.StaticPropertyChanged` 即时启停主窗口加载动画、Composer 启动动画与 Monitor 无限循环状态动画；将动画开关提升至 `GeneralSettings.AnimationsEnabled`（兼容迁移旧 `Monitor.AnimationsEnabled`）并移至设置「常规 → 外观」；`App.xaml` 下拉箭头旋转与 `MonitorWindow` 任务选择器 Popup 淡入均接入 `DesktopMotionPreferences`；WPF 动效时长统一收敛到 `GeneratedDesignTokens.Motion*` 刻度 |
| UI-414 | ✅ | 新增主题化 `::selection` 样式；Vue 与 WPF 滚动条均放宽至 `10px`；全部禁用光标统一收敛为 `cursor: default`（0 处 `not-allowed`） |
| UI-415 | ✅ | `McpSettings` 导入按钮改为参数化词条（单/复数）；`SettingsModal` 与 `TaskManagementView` 搜索大小写折叠改用 `toLocaleLowerCase(locale.value)`；`WorkspaceGitPanel` 提交日期改用 `Intl.DateTimeFormat(locale.value, ...)` 并本地化 `detached`；`ContextSessionPanel` 成本改为 `Intl.NumberFormat(locale.value, { style: 'currency', currency: 'USD' })` 并本地化底部 `Session` 标识 |
| 7.3 护栏 | ✅ | 新增零依赖样式检查器 `scripts/lint-styles.mjs`（约束 `border-radius`、`z-index`、`transition-duration`、`spacing`、原始颜色与 `--color-tone-N`、`!important` 白名单、`outline: 0/none`、ID 选择器特异性等），接入 `npm run lint:styles`、`npm run build` 与 `scripts/build.ps1` 与 token `--check` 并列执行，并在 `ui-component-boundaries.acceptance.test.ts` 中同步断言 |

---

## 8. 跨阶段验证方法

每个阶段完成时执行一次：

1. `node scripts/generate-design-tokens.mjs --check`，`src/PiCompanion.Chat` 下 `npm test` 与 `npm run build`，`dotnet build` 与 `dotnet test`。
2. 开发预览视觉回归：`npm run dev` 后访问 `?preview=transcript`、`?preview=settings`、`?preview=commit-diff`，在深浅主题、中英文、1440 / 1100 / 940 / 760 / 640 宽度下截图对比。
3. 对比度扫描：在预览页注入脚本遍历可见文本，按 WCAG 公式计算前景与合成背景的对比度，列出低于 4.5:1 的非禁用文本（本次审核使用的方法，可沉淀为开发脚本）。
4. 键盘走查：从页面顶部连续 Tab，确认焦点顺序合理、每一步都有可见焦点；对弹窗、下拉、菜单逐一验证 Esc 与焦点归还。
5. 桌面程序人工走查：在真实 WebView2 中验证 Monitor、Composer、托盘、主题切换、语言切换、125% / 150% 缩放与多显示器。

## 9. 本次未覆盖与后续待确认

- 未运行真实桌面程序，WPF 条目均为源码结论，需在阶段 2、3 实施时运行验证。
- 未覆盖 Explorer 右键菜单（C++ `IExplorerCommand`）的显示文案与图标。
- 未做真实读屏软件（讲述人 / NVDA）全流程测试，阶段 3 验收时补做。
- 预览中待发送区倒计时停在 “0 秒后自动开始” 的现象可能是缺少 Bridge 导致，需在真实环境确认。

## 10. 做得好的部分（保持）

- `design/design-tokens.json` 单一来源，构建时校验生成结果一致。
- 手写样式零硬编码颜色、零浅色补丁；字号 token 采纳率超过 99%，无小于 12px 的字号。
- `prefers-reduced-motion` 全局降级；Toast 正确区分 `status` 与 `alert`；切换语言同步 `<html lang>`。
- `.main` 与 `.management-main` 使用容器查询；定时任务表窄宽度下自动变成卡片布局。
- 正文使用 1.68 阅读行高与 `overflow-wrap: anywhere`，长文本与中文阅读舒适。
- WPF 侧已有完全访问与未信任工作区的确认门禁、多显示器与休眠恢复处理、加载页的重试与诊断复制。
