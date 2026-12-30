# TokenFloat 1.0.1 Windows版
<img width="632" height="946" alt="image" src="https://github.com/user-attachments/assets/1789cc91-3343-428b-8698-d010f7feb5ca" />
<img width="1374" height="1048" alt="image" src="https://github.com/user-attachments/assets/8765de3a-e6da-49bb-b287-a2a00d7746ac" />
<img width="1384" height="1058" alt="image" src="https://github.com/user-attachments/assets/ac74d917-4b7f-4ee1-b9b9-d88f09d2f00a" />

本版依据 [sixiaohanle/token-float](https://github.com/sixiaohanle/token-float/tree/72c01fd180879c73eb722dd55593b4c47ce92983) v0.8.1 ,改进小猫图集、尺寸、配色、统计逻辑与 MIT 许可。Windows 版独立维护。

## 1.0.1 修复

修复 Windows .NET Framework 启动时找不到 String.TrimEnd(Char) 和读取日志尾行时找不到 String.TrimEnd() 的问题。程序已用 Microsoft .NET Framework 4.8 参考程序集重新编译。更新前请退出旧版。原有本机设置与统计文件保留。

## 快速开始

1. 使用 Windows 10 或 11 的 64 位系统，需 .NET Framework 4.8 或更新版本和系统 SQLite 组件。解压运行包到你想保留的本地文件夹，双击 TokenFloat.exe。无需管理员权限、API Key、Python 或 Node.js。可右键创建快捷方式。
2. 看屏幕右上角的小猫。首次会在后台扫描已有日志，点击小猫查看进度。请在本机用 Codex 或 Claude Code 完成一次有输出的对话，打开面板查看今日累计。没有本机记录的网页对话不会计入。
3. 单击展开，拖动移位。拖动展开面板左下角调整尺寸。点击外部或按 Esc 收起。滚轮浏览会话，右键打开菜单。托盘图标有输出时显示速率，悬停看累计，单击展开。
4. “设置 → 常规”可切换显示位置、猫咪动画、登录时启动和中文数字。默认关闭自启动。隐藏某一来源只影响展开面板，停用数据读取请到“设置 → 数据来源”。
5. “用量统计”支持总共、分来源、每日、每周和累计。悬停色块查看数据，在图中滚轮翻阅日期，在下方列表滚动查看每日用量。

## 读数

- T/s 是根据本地日志估算的每秒输出 token。空闲显示 0，缺少可用样本时显示短横线。记录通常分批写入。若生成很快结束，可能只看到结束后的平均值。活跃样本保留 20 秒，已结束对话保留约 2 分钟。
- 今日与历史按电脑本地日期统计。用量还包括输入。Codex 优先使用逐响应的 total_tokens，同轮旧版累计快照会被替代。Claude Code 合并重复消息并计入缓存读写。Antigravity 每段生成结束后，根据 steps 的元数据统计。
- 显示的是可读取的会话用量，无法据此推算订阅剩余额度或账单。日志未落盘、已删除、缺少时间或格式变更均会影响结果。没有原始日志且仅有状态库总数的 Codex 归档不补估。旧式 Antigravity .pb 文件不支持。本版不联网检查更新。

## 数据来源

默认检测以下位置。可在“数据来源”选择工具主目录，单击“重新扫描”补录，已记录的事件会去重。

| 来源 | 默认位置 |
| --- | --- |
| Codex | %USERPROFILE%\.codex 下的 sessions、archived_sessions，读取 .jsonl 和 .jsonl.zst。优先采用 CODEX_HOME |
| Claude Code | %USERPROFILE%\.claude\projects 下的 .jsonl。优先采用 CLAUDE_CONFIG_DIR |
| Antigravity | %USERPROFILE%\.gemini 中 antigravity\conversations、antigravity-ide\conversations 和 conversations 中的 .db |

目录未找到时可选择自定义路径。单独选择 sessions、archived_sessions、projects 或 conversations 时只扫描该目录。跳过目录联接与符号链接。单行超过 8 MiB 或单份归档展开达到 4 GiB 时可能只计入部分内容。请只选择信任的本机日志目录。

## 隐私、更新和退出

程序在本地读取会话日志与相关索引，可能看到会话标题。程序不请求登录，也没有上传或自动更新功能。用量数据库保存来源与事件的散列标识、日期、用量及扫描记录，不保存聊天正文。设置文件可能包含所选目录。关闭来源后停止读取，原有历史仍保留。如需移除程序，先在常规设置关闭登录启动，再从右键菜单退出，删除程序目录即可。如需清除历史和设置，退出后另行删除 %LOCALAPPDATA%\TokenFloatWin，清除后已删除的原日志无法再补录。

此版未经代码签名，Windows 可能提示发布者未知。请保留系统安全检查，核对随附 SHA-256、用 Windows 安全中心扫描，或审阅源码后自行构建。不要运行来源不明的同名文件。
