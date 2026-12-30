# Skydive · DeepSeek Harness 桌面助手

在 DeepSeek Harness 里输入 `/skydive`，选一个 Windows 窗口，用文字或语音告诉 AI 你想做什么。它可以在窗口上标出下一步要点的位置，也可以在你逐步确认后操作鼠标和键盘。

**[下载 Windows x64 安装包](https://github.com/linst69/dsh-skydive/releases/latest)** · [从源码构建](#从源码构建) · [反馈问题](https://github.com/linst69/dsh-skydive/issues)

这是独立的社区插件，使用当前 DSH 会话的模型和账户，无需另填 API Key。默认仅读取窗口控件并标注，分享截图和实际操作都需要主动开启。

| 选择窗口与权限 | 确认一次操作 |
| --- | --- |
| ![在浮窗中选择目标、模式和截图权限](docs/setup.png) | ![确认或拒绝点击测试窗口的按钮](docs/confirm.png) |

## 快速开始

1. 使用 Windows 10/11 x64，先运行过一次 DeepSeek Harness 桌面版，确认普通聊天可用，然后完全退出桌面版（包括托盘）。
2. 在 [Releases](https://github.com/linst69/dsh-skydive/releases/latest) 下载文件名以 `-win-x64.zip` 结尾的安装包。完整解压后双击 **install.cmd**，看到 Installed 后重启 DSH。无需管理员权限。安装包包含未签名的本地程序，GitHub 自动生成的 Source code 压缩包需要先编译。
3. 打开需要帮助的软件，例如记事本。在 DSH 空闲会话点击输入栏的取景框图标，或输入 **/skydive**。也可以用 **/skydive 帮我标出查找按钮** 预填任务。
4. 核对下拉框中的窗口，选择模式并输入任务。按 **Ctrl + Enter** 或点击「开始任务」。期间可用「补充要求」纠正下一步，回复出现在原会话里。任务结束后需重新开始才能继续读取。
5. 点 **停止**、关闭浮窗或按 **F8** 即可中止。若 F8 已被别的程序占用，浮窗底部会提示。也可在原会话执行 **/skydive stop**。停止不会撤回已完成的动作。

### 通过 DSH 插件管理器安装

**桌面版**的插件配置由应用管理。请在 dsh-market 中核对来源为 **linst69/dsh-skydive**。若尚未收录或暂时搜不到，请按上方「快速开始」使用 Windows ZIP 安装包。[查看收录进度](https://github.com/awesome-dsh-plugin/awesome-dsh-plugin/pull/28179)。

**本机 Web 版**可以通过以下命令安装市场条目使用的 [v1.0.0 预编译包](https://github.com/linst69/dsh-skydive/releases/download/v1.0.0/dsh-skydive-1.0.0.tgz)。这条命令仅修改 `web` 配置。

```powershell
dsh plugin --profile web add https://github.com/linst69/dsh-skydive/releases/download/v1.0.0/dsh-skydive-1.0.0.tgz
```

请勿省略完整地址，npm 上的同名包属于其他项目。如果已经安装了其他同名插件，请先核对来源，避免覆盖。通过市场或 DSH 命令安装后，使用 DSH 的插件管理器卸载。若要从 ZIP 安装方式切换过来，请先使用原 ZIP 内的 `uninstall.cmd` 卸载旧版。

## 两种模式

| 模式 | 能做什么 | 建议先试 |
| --- | --- | --- |
| 观察和标注（默认） | 读窗口标题和可访问性控件，在桌面显示短暂的蓝色标注。无法执行输入 | 帮我标出“编辑”菜单，告诉我怎么查找文字 |
| 逐步确认后操作 | 在上面基础上，允许单击、双击、右击、滚动、短距离拖动、输入单行中文和常用按键。每次操作都需确认 | 在空白记事本中输入“你好，Skydive”，不要保存 |

**同时分享窗口截图** 独立开关，默认关闭。打开后，每次观察会附带所选窗口客户区的 JPEG 图片，适合画布、图形和自绘界面。需要 DSH 视觉模型或已配置的视觉路由。控件模式可用于文本模型。画面变化后需要重新观察，无法定位时请手动接管。

**语音输入** 按钮聚焦任务框并唤起 Windows 的 Win + H 语音键入。说完后结束听写，核对文字并发送。补充指令也可听写。需要 Windows 支持的输入语言、可用麦克风及相应的在线语音权限。语音由 Windows 处理，插件不录音，没有常开麦克风或持续同传。若按钮未唤起听写，请点击任务框后按 Win + H。也可直接使用文字。

## 窗口与隐私边界

- 发起任务会把任务文本加入本轮会话。只有点击「开始任务」后才注册本轮工具。插件只在当前会话开放所选模式，最多 10 分钟。一次只接管一个窗口。模型调用速度和可用性取决于 DSH 配置。
- 控件信息、标题、允许的截图、操作参数和回复可能被 DSH 保存或发送至模型服务商。程序跳过被 UI Automation 标为密码的控件，但其他敏感文字和截图仍可能可见。不要选择带有密钥、私人通信或金融信息的窗口。
- 仅使用所选窗口的客户区。弹出菜单、新对话框、管理员权限程序、受保护视频、游戏和部分自绘应用可能无法读取或操作。需要换窗口时请停止并重新选择。遇到黑屏请关闭截图并尝试控件模式。
- 蓝色标注可穿透。鼠标动作会移动系统指针，确认执行时请暂时松开鼠标和修饰键。输入作用于目标程序当前焦点，焦点、控件或位置变化时可能拒绝执行。操作前核对界面和内容，拒绝意外请求。发送、删除、支付、授权、输入密码等请自行处理。
- 操作通过 Windows UI Automation 与系统输入实现。窗口内的行为可能影响其他程序或外部服务，确认框不能隔离这些后果。请仅使用可信模型及本地会话。插件不另开网络端口，不要求关闭 DSH 权限保护。

## 安装位置、更新与卸载

安装脚本优先使用桌面版自带的 node.exe，其次使用 PATH 中的 Node.js 22+。默认目标是 %USERPROFILE%\.dsh 下的 desktop 配置，设置了 DSH_HOME 时使用该目录。脚本在 plugins 下复制运行文件，通过目录联接和本地 link 依赖注册 bundle。它不会重新安装其他插件。每次变更都先将 package.json 备份到 backups\dsh-skydive 下，旧版插件也会归档在这里。

更新时退出 DSH，解压新版并执行 install.cmd。卸载时退出 DSH，执行 **uninstall.cmd**，重新打开 DSH。插件卸载不会删除已有会话、附件或备份。若图标不显示，请直接输入 /skydive 并检查是否启用了插件。若安装失败，确认完整解压、DSH 已退出、所在卷支持 NTFS 目录联接。

高级用法可以在已初始化的 Windows 本机 Web 配置执行 `node setup.mjs install web` 和 `node setup.mjs remove web`。仅建议在本地交互式桌面使用。DSH 插件接口仍在变化，本包依据 0.2.2-rc.5 桌面版和 0.2.1-rc.5 CLI 的接口开发。

## 从源码构建

需要 Windows x64、Git、Node.js 22+ 和 .NET Framework 4.x 的 C# 编译器。用 PowerShell 在本机执行以下命令，无需安装 npm 依赖。

```powershell
git clone https://github.com/linst69/dsh-skydive.git
Set-Location dsh-skydive
.\build.ps1
node --test test/*.test.mjs
```

编译生成 `bin\Skydive.exe`。测试使用临时配置目录，完成后可自行运行 `.\install.cmd` 安装到本机 DSH。

- index.js、tools.js 和 transport.js 分别负责会话生命周期、模型工具与子进程管道。client.js 提供输入栏入口。
- native 目录包含 WPF 浮窗、标注、截图和输入实现。setup.mjs 负责安装、备份和卸载。

## 反馈与许可

提交问题时请附 DSH 版本、Windows 版本、显示缩放比例和复现步骤。请勿上传密钥、个人会话、未脱敏截图或完整的 DSH 配置文件。

本项目采用 [MIT 许可证](LICENSE)。
