# 团栗 · Windows 桌宠 5.0.0

[下载 Windows 安装包](https://github.com/yufind111-hub/Tuanli/releases/download/v5.0.0/Tuanli-Setup-v5.0.0.exe) · [版本说明、免安装版与校验值](https://github.com/yufind111-hub/Tuanli/releases/tag/v5.0.0)

团栗、蜜糖蜂、海盐鲸、海绵宝宝和鲍勃可以陪你打字、玩球、休息和在桌面漫游。右键打开管理中心，选择伙伴并调整互动设置。

## 5.0 的陪伴功能

- 伙伴会在空闲时根据性格与状态选择活动。可在「人设与记忆」中调整陪伴方式。
- 按角色设置性格、语气和记忆。聊天记录在本机按 Windows 用户加密保存。
- 普通互动无需下载模型。需要 AI 对话时，可在聊天设置中选择本地模型、Open-LLM-VTuber 或兼容 OpenAI 的服务。使用外部服务会将对话发送到相应服务，可能产生费用。

## 安装与更新

适用于 Windows x64 和 .NET Framework 4.8。下载 Tuanli-Setup-v5.0.0.exe，退出正在运行的团栗后安装。免安装版直接运行 Tuanli.exe。

这是历史版本的重建包。已经使用更高版本的用户请勿直接降级。更新前请备份 %LOCALAPPDATA%\Tuanli。

## 从源码构建

在仓库根目录打开 Windows PowerShell，运行以下命令。

```powershell
.\build.ps1 -Test
```

生成的程序、安装包和 SHA-256 校验文件位于 dist 目录。构建使用本地资源，无需模型或 API 密钥。

本次发布保留 5.0.0 的应用与安装程序源码，补齐缺失的构建脚本、角色图片、图标和帮助文件。第三方角色及素材的权利归各自权利人所有。
