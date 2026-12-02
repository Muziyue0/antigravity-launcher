# Obsidian Prism 共存

从 v1.12.1 开始支持已安装的 Obsidian Prism。我们的启动器继续直接启动真正的 Antigravity，确保主进程及后台继承选定代理，同时补上 Prism 所需的本机调试桥参数。

## 原因

Prism 的官方启动参数辅助模块使用 `--remote-debugging-port=0`。它通过后台守护进程发现宿主的本机桥并加载界面。Prism 修改过的原始快捷方式包含这个参数；我们的稳定入口启动客户端时不经过该快捷方式，旧版本仅添加代理参数，因此可能丢失美化接入条件。

新版在同一次客户端启动中使用：

```text
Antigravity.exe --proxy-server=http://127.0.0.1:<独立代理端口> --remote-debugging-port=0
```

同时保留 HTTP_PROXY / HTTPS_PROXY / ALL_PROXY 和回环 NO_PROXY，仅对本轮子进程设置。CDP 参数仅用于桌面客户端，不会添加到模型测试 CLI。

## 使用

1. 使用 Prism 自身的安装程序完成安装；本启动器不会安装、更新或执行它的安装脚本。
2. 在“连接设置”查看 **Obsidian Prism 兼容 · 下次启动生效**，默认允许对已安装插件启用。
3. 保存工作，正常退出已打开的 Antigravity，再从代理启动器进入。当前正在运行的进程无法靠修改参数补上桥，不强制重启。
4. 插件守护进程正常运行时，会负责加载美化。没有出现美化时，用 Prism 官方诊断检查安装和守护进程；本启动器不会读取桥令牌来验证注入。

检测仅查看当前用户标准目录 `~/.gemini/config/plugins/obsidian-prism` 的公开 `plugin.json` 元数据和守护入口文件是否存在，不读取插件配置、账号密钥或 CDP 令牌。检测不到完整安装、取消勾选兼容时，不追加调试桥参数。便携自定义插件目录尚未自动支持。

“检测到插件”不代表进程正在工作，也不代表界面注入成功。桥采用宿主 / Prism 要求的随机本机端口模式；不添加开放所有网卡、允许任意来源、忽略证书或关闭沙箱的参数。启用桥会允许受信任的本机插件访问客户端界面，应只在信任所安装插件时使用。

## 更新与重开

Antigravity 更新或插件的独立重开流程可能改变启动参数、环境及进程身份。发生这种情况，请保存并退出后，通过代理启动器重新验证进入；不要把插件单独重开视为已重新验证代理。我们不接管 Prism 的更新、注入和全部重启生命周期。

Prism 也可能借用 Antigravity 的运行时执行 sidecar / 守护脚本；启动器会排除已知运行时脚本签名，避免把这类后台进程当成已打开的桌面主程序。

## 来源与授权

- [Obsidian Prism README](https://github.com/RMvdesi/obsidian-prism)
- [启动参数定义](https://github.com/RMvdesi/obsidian-prism/blob/main/src/platform/shortcut-flags.cjs)
- [宿主重开守卫](https://github.com/RMvdesi/obsidian-prism/blob/main/src/daemon/relaunch-guard.mjs)

Prism 为独立的 GPL-3.0 项目。本仓库只实现启动参数兼容，不复制、捆绑或重新授权 Prism 源码和二进制。我们的启动器仍采用 MIT 许可证。

回归覆盖插件元数据检测、显式关闭、缺失安装时不启用、参数组合、禁止公网与安全绕过参数、守护进程过滤和真实受控子进程的代理环境继承。受控子进程是测试 EXE，不是真正的 Antigravity；不能据此宣称真实美化注入已经完成。
