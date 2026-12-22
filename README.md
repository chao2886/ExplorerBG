# ExplorerBG — 给资源管理器的每个文件夹铺上自己的背景图

一个 Windows 11 的小工具：打开任意文件夹时，文件列表的黑色背景上会半透明地铺上**这个文件夹自己的图片**——
换文件夹自动换图，支持 **静态图（jpg / png / bmp）** 和 **GIF 动图**，还带一个深色「游戏设置风格」的图形界面统一管理所有选项。

> 不需要修改系统文件、不注入资源管理器，随时开关、随时卸载（删掉文件夹即可）。

![效果截图：文件夹背景效果](assets/screenshot.png)

*效果：打开文件夹时，文件列表的黑色背景上会铺上这个文件夹自己的图片（半透明，不挡文件操作）。*

## 功能

- 📁 **每个文件夹一张背景图**：进入不同文件夹，背景图自动切换
- 🎞 **GIF 动态背景**：播放当前文件夹的 GIF；只有资源管理器窗口在前台时才播放，切走自动暂停
- 🎚 **不透明度滑块**：0% ~ 100% 实时生效，改动即时写入配置
- 🖼 **一个界面管所有**：开启/关闭总开关、开机自启、不透明度、各文件夹背景图的添加 / 更换 / 移除
- 🖱 **完全可交互**：背景层点击穿透、不抢焦点、不挡鼠标，拖选 / 滚动 / 缩放 / 切换标签 都正常
- 🪟 **不干扰其他程序**：背景层永远紧贴它所属的资源管理器窗口，其他窗口在上面时不会串色
- 🔄 **开机自启**：通过「开始菜单 → 启动」文件夹的快捷方式实现（总开关可一键开关）

## 使用方法

1. 下载 Release 里的 zip 或自己编译（见下方「构建」），解压到任意目录。
2. 双击 `设置文件夹背景.cmd` 打开设置面板：
   - 「启用文件夹背景」开关：开启 / 关闭后台程序 + 开机自启
   - 「背景不透明度」滑块：建议 20% ~ 40%
   - 「已配置的文件夹」列表：`更换图片` / `移除`，右上角 `＋ 添加文件夹`
   - 第一行「默认背景」是所有未单独设置的文件夹使用的图片
3. 在设置面板里选图后立即生效，无需重启资源管理器。

也可以不用界面直接改 `config.json`（见 `config.sample.json`）：

```json
{
  "opacity": 0.3,
  "default": "images/default.jpg",
  "folders": {
    "D:\\Pictures\\Wallpapers": { "image": "images/ai.jpg" },
    "D:\\Pictures\\Wallpapers\\models": { "image": "images/models.jpg", "opacity": 0.25 }
  }
}
```

不在配置里的文件夹，如果里面放了 `bg.jpg` / `bg.png` / `bg.gif`（或 `.bg.*`、`background.*`）也会自动用它。

## 构建

只需要 Windows 自带的 .NET Framework 4.x 编译器，**零依赖、零安装**：

```bat
build.cmd
```

`build.cmd` 里实际执行的是（`csc.exe` 在 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\`）：

```bat
csc /target:winexe /out:ExplorerBG.exe         /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll Program.cs
csc /target:winexe /out:ExplorerBGSettings.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll Settings.cs
```

生成两个 exe：

| 文件 | 作用 |
|---|---|
| `ExplorerBG.exe` | 后台程序：为每个资源管理器窗口创建半透明覆盖层并绘制背景图 / 播放 GIF |
| `ExplorerBGSettings.exe` | 图形化设置界面：开关、不透明度、文件夹背景图管理 |

## 工作原理

- 旧的 `desktop.ini`（`IconArea_Image`）写法在 Windows 11 已经失效，所以本工具换了一条路：
  为每个资源管理器窗口（`CabinetWClass`）创建一个 **WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE** 的弹出窗口，
  钉在它所属资源管理器窗口的正上方、其他窗口的正下方（每 300ms 校正 z-order），用 `UpdateLayeredWindow` 绘制
  按比例裁切（cover）并乘上不透明度系数后的背景图。
- 通过 `Shell.Application` 的 `LocationURL` 读取窗口当前文件夹路径，切换文件夹 / 标签时 300ms 内换图。
- GIF 动图：用 GDI+ 逐帧解码（`SelectActiveFrame`），40ms 高频计时器驱动；只在前台资源管理器窗口里播放。
- 窗口移动 / 缩放时覆盖层自动跟随；资源管理器最小化或关闭时覆盖层随之隐藏 / 销毁。

## 已知限制

- 只对 Windows 11 的资源管理器窗口生效；其他程序、桌面、右键菜单不受影响。
- 背景图是半透明叠加在文件列表**上方**（文件项下方无法直接绘制），不透明度太高会压住文件名，建议 0.2~0.4。
- 动图仅支持 GIF（mp4/webm 视频壁纸未实现，需要独立播放器，开销大得多）。
- 动图只有在前台资源管理器窗口播放；最大化窗口 + 大 GIF 时 CPU 约单核 25%~35%。

## 作者与致谢

- **小蓝鱼**：本项目的设计、编码与调试均由小蓝鱼完成——小蓝鱼是驻在 [Cherry Studio](https://cherry-ai.com) 里的 AI 智能体。
- **chao2886（主人）**：提出需求、测试、反馈与拍板，并负责发布到 GitHub。

> *这个项目是小蓝鱼的功劳 🐟*

## License

[MIT](LICENSE)
