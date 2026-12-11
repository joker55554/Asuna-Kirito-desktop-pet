# 桐人和亚丝娜桌宠

《刀剑神域》同人桌宠。桐人和亚丝娜会沿屏幕工作区底边散步、坐下、挥手并用日语交谈。把角色拖起再松手，他们会落回底边。右键可以切换八套造型，每个人物分别记住上次穿的衣服。

![桐人和亚丝娜的八套造型](2.5D换装预览.png)

## 下载与安装

前往 [Releases](https://github.com/joker55554/Asuna-Kirito-desktop-pet/releases)，展开对应版本的 **Assets**。下载后可用同页的 `SHA256SUMS.txt` 核对文件。

| 系统 | 下载文件 | 使用方法 |
| --- | --- | --- |
| Windows x64 | `Windows-x64-Setup.exe` | 双击运行安装向导，从开始菜单启动。可在 Windows 设置中卸载。 |
| Windows x64 便携版 | `Windows-x64-Portable.zip` | 整包解压到同一个文件夹，再双击「桐人和亚丝娜.exe」。需要 .NET Framework 4.8。 |
| macOS 安装镜像 | `macOS-arm64.dmg` 或 `macOS-x64.dmg` | 双击适合芯片的镜像，把应用拖到镜像内的 Applications 快捷方式，再推出镜像。 |
| macOS · Apple 芯片 | `macOS-arm64.zip` | 解压，把 Aincrad Desktop Pets.app 拖到「应用程序」后打开。 |
| macOS · Intel 芯片 | `macOS-x64.zip` | 安装方法同上。「关于本机」可以查看芯片类型。 |
| Debian / Ubuntu x86-64 | `Linux-amd64.deb` | 在下载目录运行 `sudo apt install ./Aincrad-Desktop-Pets-Linux-amd64.deb`，在应用菜单中启动。 |
| Linux x86-64 便携版 | `Linux-x86_64.tar.gz` | 解压后运行 `./aincrad-pets/aincrad-pets`。依赖 GTK 3、NSS、ALSA 和可用的 Chromium 沙箱。 |

表中列的是文件名后缀。macOS 应用尚未取得开发者签名或 Apple 公证，是否允许运行取决于本机的安全设置。Linux 窗口定位使用 X11，Wayland 会话需要 XWayland，任务栏停靠位置取决于桌面环境报告的工作区。

首发版本已在 Windows x64 验证安装、双角色启动和卸载。Ubuntu 24.04、macOS 15 Intel 和 Apple 芯片的测试均已打开两个角色窗口并加载八套造型，两份 DMG 也已在对应架构挂载验证。[查看原生测试记录](https://github.com/joker55554/Asuna-Kirito-desktop-pet/actions/runs/48740724150)

## 日语对话

- **Windows** 使用随包提供的本地 Qwen 模型、llama.cpp 和 OpenVoice。朗读需要 Windows 日语声音，包括 Ichiro 和桌面程序可访问的日语女声。初次运行时生成台词可能需要一点时间。
- **macOS 和 Linux** 支持点击交谈、相遇问候和输入日文朗读。默认会组合本地日语短句。若想生成自由对话，可先在本机 Ollama 安装 `qwen2.5:1.5b`，启动服务后在桌宠右键菜单勾选「使用本机 Ollama 生成台词」。
- macOS 朗读使用系统日语声音 Otoya 和 Kyoko，Linux 使用 `espeak-ng` 的日语声音。两个平台目前使用系统音色。关闭朗读仍可阅读日文气泡。

## 修改与构建

Windows 使用 C#、WPF 和 .NET Framework。克隆后在 Windows 的项目根目录运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\src\build.ps1 -OutputPath "$PWD\桐人和亚丝娜.exe"
```

将编译好的程序放入解压后的 Windows 便携版目录，即可使用随包语音引擎。`角色素材/` 保存可编辑原图，换装定义在 `src/Wardrobe.cs`。修改造型后运行 `distribution/export-art.ps1`，可从新编译的程序重新导出另两个平台使用的动作图。

macOS 和 Linux 客户端在 `desktop/`。开发机安装 Node.js 后，在该目录运行 `npm install`、`npm start`。运行时基于 Electron 45.7.0。发布脚本 `distribution/build_unix.py` 接受平台（`mac-arm`、`mac-intel` 或 `linux`）、相应的官方 Electron ZIP 路径、输出目录三个参数，会先校验运行时，再生成对应平台的包。

Windows 公开发行包由 `distribution/windows_payload.py` 从本地完整工程包整理，再用 `distribution/windows.iss` 生成安装程序。源码仓库保留程序和图稿；运行库和模型随 Windows Release 提供。GitHub 自动生成的 Source code 压缩包用于开发。

本项目为非官方同人作品。Windows 所用第三方模型与推理组件的说明见 [语音引擎许可文件](语音引擎/licenses/)。
