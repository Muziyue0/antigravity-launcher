# 手机 Remote Control 与代理兼容

v2.1.0-beta.2 增加独立路由选项，旨在处理“启动器中模型正常、手机一直 Connecting to instance，而原生启动正常”的情况。它是针对网络路径差异的兼容方案，不能仅凭模型测试确认 Remote 已修复。

## 如何使用

1. 保存工作，正常退出客户端和旧启动器，再安装新版本。
2. 打开工作台 → 连接设置 → 手机 Remote 兼容。默认开启“Remote 隧道使用原网络”。更改需下次从启动器启动生效。
3. 模型验证通过并启动后，在手机刷新远程页面、选择同一台机器，确认能加载已有对话，再发送一条短消息检查同步。
4. 若不通过，关闭此项、正常重启对比；不要反复清空登录或重装。

## 实际改动

客户端的 HTTP_PROXY、HTTPS_PROXY、ALL_PROXY 和 Chromium --proxy-server 仍指向独立本地代理。仅向该客户端环境的 NO_PROXY / no_proxy 和 Chromium --proxy-bypass-list 增加 jetski-webchannel.googleapis.com。该地址来自本机 CLI RemoteControl 日志的服务下发信息，不对 *.googleapis.com 放行。CLI 模型测试保持原代理设置。

“原网络”指客户端绕过本程序的显式独立代理，并不新建第二个系统代理。路由器代理、透明 TUN 等仍由用户现有网络决定。若依赖浏览器系统代理才能访问 Remote，绕过环境代理不保证复现原生应用全部行为；此模式不保证所有网络都成功。不会开启 LAN 监听、端口映射、关闭证书校验或暴露本地服务。

## 检查边界

模型通道和 Remote 隧道是独立服务：CLI 的 AGY_OK 只证明该模型通道。本机日志确认了 Remote 地址，但未记录本次手机失败的明确原因。原生启动成功的对照支持代理路由有关，无法单独证明节点、传输协议或代理环境变量中的哪一项导致。

自动化测试使用 Windows curl 子进程和本地 HTTP 假服务，验证 Remote 绕过、模型继续走代理、仿冒后缀不绕过、关闭兼容后恢复代理；没有 Google 身份认证、真实 TLS Remote 隧道或手机端到端验证。运行中恢复仅重连模型域名，不主动关闭 Remote 隧道。

官方参考：[Remote Control](https://antigravity.google/docs/remote-control/)。远程实例需与手机使用相同账号，主机保持在线。
