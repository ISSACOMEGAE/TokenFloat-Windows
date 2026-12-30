# Windows 本地构建与检查

项目采用 C# 5、.NET Framework 4.8、WinForms、System.Drawing 和 Windows 自带的 winsqlite3.dll。编译依赖均随源码提供。库版本、NuGet 包内的相对路径和 DLL 的 SHA-256 见 lib/packages.txt。程序将 DLL、图集和许可证嵌入 EXE，运行期间不下载组件。

- 在 Windows x64 上，解压源码，打开命令提示符进入有 build.cmd 的目录。运行 build.cmd 生成 TokenFloat.exe。脚本调用系统自带的 .NET Framework 64 位 C# 编译器。
- 运行 build.cmd test 生成并运行 Checks.exe。测试使用临时文件夹，创建合成日志、SQLite 和压缩样本，不读取本机实际用量。界面样图生成在当前目录的 preview 子目录。
- tests/Icon.cs 是移植自上游 GenerateIcon.swift 的独立图标生成工具，默认使用已生成的 assets/Meter.ico。
- 运行包通过 Mono C# 编译器交叉编译，指定 -nostdlib -noconfig 并显式引用 Microsoft.NETFramework.ReferenceAssemblies.net48 1.0.3 的 .NET Framework 4.8 参考程序集。输出为 x64 Windows GUI 程序。开发时在 Mono 上使用系统 SQLite 对应接口测试，使用相同绘制代码离屏生成界面。未在实体 Windows 桌面验证托盘、置顶、拖放和开机启动。不同编译器或重新构建的文件哈希可能不同。
- 上游提交为 72c01fd180879c73eb722dd55593b4c47ce92983。用量处理在 Transcript.cs、Antigravity.cs、Monitor.cs 和 Data.cs 中。Paint.cs 与 Settings.cs 绘制界面。Desktop.cs 负责 Windows 交互。Bootstrap.cs 是程序入口。
