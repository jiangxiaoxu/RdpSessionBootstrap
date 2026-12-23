# RDP Session Bootstrap

Windows 开机登录辅助工具. 服务启动后连续 10 秒未发现任何已登录用户会话, 才会用安装账号连接本机 RDP (`127.0.0.1:3389`). 登录成功后, 服务等待桌面就绪, 只关闭自己的 RDP 客户端并保留会话, 让登录后自启动的程序继续运行.

**[下载 0.2.0 单文件安装器](https://github.com/jiangxiaoxu/RdpSessionBootstrap/releases/download/v0.2.0/RdpSessionBootstrap-Setup-0.2.0.exe)** · [SHA-256 校验文件](https://github.com/jiangxiaoxu/RdpSessionBootstrap/releases/download/v0.2.0/RdpSessionBootstrap-Setup-0.2.0.exe.sha256) · [最新发布说明](https://github.com/jiangxiaoxu/RdpSessionBootstrap/releases/latest)

## 安装要求

- Windows x64, 已启用远程桌面服务, 本机 RDP 端口为 3389.
- 安装账号具有 RDP 登录权限和管理员权限. UAC 提权必须保持同一账号, 不支持输入另一个管理员账号的凭据.
- 首次安装需要 Windows 账号密码, 不能使用 Windows Hello PIN.

安装包包含 .NET runtime 和所需客户端, 无需额外安装 .NET. 工具不会代为启用 Windows 远程桌面或修改其登录权限.

## 安装, 升级与卸载

1. 双击 `RdpSessionBootstrap-Setup-<版本>.exe`, 同意 UAC 提权.
2. 首次安装输入当前 Windows 账号密码, 点击"安装".
3. 成功后点击"完成"关闭窗口. 服务设为自动启动, **下次开机生效**, 安装时不会立即发起 RDP 登录或重启.

已有安装时, 新版本显示"升级", 同版本显示"修复", 较旧安装包不能覆盖更高版本. 升级和修复必须使用原安装账号, 保留配置, 加密凭据和日志, 无需重新输入密码, 同样在下次开机生效.

卸载可通过 Windows 设置的"已安装的应用", 或再次运行安装器并点击"卸载". 卸载会停止本服务及其客户端, 删除安装文件, 配置, 凭据和日志, 不注销已有用户会话. 下载的安装包会保留.

Windows 账号密码变更后仍需卸载再安装. 升级和修复会保留原凭据.

## 运行行为与日志

1. 服务启动时和接下来的 10 秒内检查用户会话, 观察期结束时和 RDP 认证前再次检查. 只要发现任一账号已有登录会话, 包括已断开但未注销的会话, 就跳过本次登录.
2. Windows 自动续期本机 RDP 自签名证书后, 服务会核对本机证书库、主机名和 RDP 监听器绑定. 全部匹配才使用新证书的 SHA-256 指纹严格校验连接, 无需重装. 其他证书冲突会终止本次登录.
3. 检测到安装账号的会话进入 `Active` 后, 服务至少等 1 秒, 并检查 Windows 是否已通知该会话的桌面就绪. 还未收到通知时最多等到 `Active` 后 5 秒. 服务只关闭本次启动的客户端, 不注销用户, 也不按会话编号断开连接. 如果客户端提前退出或服务收到停止请求, 会立即结束等待.

每次服务启动最多尝试登录一次, 不自动重试. 运行结束后服务显示 `Stopped` 属于正常状态.

在安装器中点击"打开日志文件夹"即可查看日志, 安装或升级完成后仍可使用该按钮. 目录为:

```text
C:\ProgramData\RdpSessionBootstrap\logs
```

每次服务启动创建独立的 `service-<UTC时间>-<唯一标识>.log`, 手动启动服务也会创建新文件. 服务启动时清理最后写入时间超过 7 天的本程序日志, 包括旧的 `service.log`. 过期文件会保留到下一次服务启动时再清理. 日志不记录密码或客户端认证输出.

## 文件与权限

安装位置固定为 `C:\ProgramData\RdpSessionBootstrap`. SYSTEM 和 Administrators 对安装目录有完全控制权. 安装账号在普通权限下的访问范围如下, 其他普通账号不授予访问权:

| 位置 | 内容 | 安装账号的普通权限 |
| --- | --- | --- |
| 安装根目录 | 下列子目录 | 通过已知路径访问子目录和读取属性, 不能列举内容 |
| `app/` | 服务, Setup 和 .NET 依赖 | 读取和执行, 不能修改或删除 |
| `client/` | RDP 客户端和第三方许可证 | 不可读取 |
| `private/` | 账号配置和 DPAPI 加密凭据 | 不可读取 |
| `logs/` | 每次运行的日志 | 只读 |

服务以 LocalSystem 运行. 密码使用机器范围 DPAPI 加密保存, 不写入命令行或日志. 升级和修复会迁移旧安装的目录权限.

安装解压目录和卸载临时副本位于系统公共数据目录 (通常为 `C:\ProgramData`) 下的 `RdpSessionBootstrap-Setup-<随机标识>` 和 `RdpSessionBootstrap-Uninstall-<随机标识>`, 仅 SYSTEM 和 Administrators 可访问. 安装临时目录在界面关闭后删除; 卸载临时副本在下次开机清理.

## 构建与验证

从源码构建, 依赖初始化和统一版本配置见 [BUILD.md](BUILD.md). 第三方补丁和许可证见 [third_party/freerdp](third_party/freerdp).

旧版已在本机验证重启后通过本机 RDP 登录、等待 5 秒后断开并保留会话, 以及后续外部 RDP 连接复用同一会话. 旧版还完成了 Windows x64 构建、升级文件替换、配置保留和失败恢复测试, 目录权限修复通过了普通权限进程访问测试和隔离模型验证.

`0.2.0` 已通过 17 项时序与会话测试及 15 项证书选择测试. 已在 Windows 上验证原地升级、证书变更识别和已有用户时跳过登录. 无人登录时的冷启动、实际桌面就绪通知时序、会话接管及完整安装与卸载流程仍待实机验收, 详见 [BUILD.md](BUILD.md#验证).
