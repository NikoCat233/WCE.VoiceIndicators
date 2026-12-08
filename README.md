# VoiceIndicators · 谁在说话？ / Who's Talking?

[Steam 创意工坊 / Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3851035894)

![VoiceIndicators 创意工坊封面 / Steam Workshop cover](WorkshopCover.jpg)

## 中文

《Worst Class Ever》的客户端语音提示模组。屏幕左侧显示正在说话的其他玩家及其实时音量，实时排名出现时，语音列表会自动避让。

当一位正在说话的老师在你的视角中隐藏姓名时，老师头顶会显示麦克风音量图标。姓名可见时沿用游戏原有的语音提示。

### 安装

在上方的 Steam 创意工坊页面点击「订阅」，等待 Steam 下载后启动游戏。

### 从源码构建

需要 .NET SDK 和已安装的《Worst Class Ever》。在仓库根目录运行以下命令，将 `GameDir` 换成游戏安装目录。

```powershell
dotnet build VoiceIndicators.csproj -c Release "-p:GameDir=D:\SteamLibrary\steamapps\common\Worst Class Ever"
```

构建后，将 `bin/Release/netstandard2.1/package/VoiceIndicators/` 整个文件夹复制到游戏安装目录下的 `Mods/`。

## English

A client-side voice indicator mod for *Worst Class Ever*. The left side of the screen shows who else is speaking and their current voice levels. The speaker list moves aside when the live rankings appear.

A microphone icon above a speaking teacher shows their voice level when their name is hidden from you. When names are visible, the game's usual voice indicators apply.

### Install

Click **Subscribe** on the Steam Workshop page linked above. Once Steam finishes downloading the mod, launch the game.

### Build from source

You need the .NET SDK and an installed copy of *Worst Class Ever*. Run the following command from the repository root and set `GameDir` to your game installation folder.

```powershell
dotnet build VoiceIndicators.csproj -c Release "-p:GameDir=D:\SteamLibrary\steamapps\common\Worst Class Ever"
```

Copy the entire `bin/Release/netstandard2.1/package/VoiceIndicators/` folder into the game's `Mods/` directory.

## 许可证 / License

模组源码采用 GNU General Public License v3.0（GPL-3.0-only）。

The mod source code is licensed under the GNU General Public License v3.0 (GPL-3.0-only).

[许可证全文 / Full license text](LICENSE)
