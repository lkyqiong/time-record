# 时间记录

Windows 原生桌面时间记录与 DDL 工具，当前应用内名称为「拾周」。支持在桌面右上角使用，收起后显示为小悬浮条。

## 下载运行

在 [Releases](https://github.com/lkyqiong/time-record/releases) 下载 `time-record-v1.0.0-windows.zip`，解压后双击 `Weeknote.exe`。

适用于 Windows 10 / 11，需要 .NET Framework 4.8。无需安装、账号或浏览器。

`查看示例.cmd` 打开独立的示例数据，不会混入正式记录。

## 功能

- 日 / 周时间轴：拖动空白时段添加记录，点击色块编辑。
- 分类统计：工作、睡觉、娱乐、生活及合计，按当前日 / 周 / 月 / 年计算。
- 时间精确到分钟，网格支持 15 / 30 / 60 分钟；跨夜自动分摊，重叠记录会被拦截。
- DDL 支持日期、具体时间、详情、完成状态；提供日、周、月、年视图。
- 日视图右侧显示时间插针，周视图显示本周事项，月 / 年日历可跳转到日期。
- 窗口置顶、拖动、边框 / 四角缩放、悬浮条、托盘和 `Ctrl+Alt+W` 展开 / 收起。
- 本机自动保存、备份恢复、JSON 导入导出和完整周记 PNG 导出。

![示例周记：七天时间记录、DDL 与分类时长](docs/weeknote-example.png)

## 数据位置

正式记录保存在 `%LOCALAPPDATA%\Weeknote\data.json`，自动备份为同目录的 `data.json.bak`。应用不上传个人记录。

示例数据保存在程序旁的 `preview-data` 文件夹。本仓库不包含运行数据与测试产生的记录。

完整操作说明见 [README.txt](README.txt)，已执行的检查与验证范围见 [VALIDATION.txt](VALIDATION.txt)。

## 本地构建和检查

在 Windows PowerShell 中执行：

```powershell
.\build.ps1
.\test.ps1
```

使用系统自带的 .NET Framework C# 编译器，无第三方依赖。编译结果位于 `release\Weeknote.exe`；配置文件会一并生成。也可传入 `-OutputDirectory` 指定其他输出目录。

当前 24 项数据检查覆盖跨夜、时段重叠、持久化、备份恢复、合并导入及日期边界。

## 首版说明

- 程序运行时尝试发送 DDL 托盘提醒；退出、关机和休眠期间不提醒。提醒是否显示取决于 Windows 通知设置。
- 已检查真实窗口布局、视图切换和边角缩放；悬浮条点击展开及完整表单保存流程尚未通过端到端自动化复核。
- 原周记参考短链制作时返回 404，时间轴暂采用全天半小时网格，可切换刻度。

## 文件结构

```text
src/             原生 WPF 界面与数据逻辑
tests/           数据模型检查
docs/            示例图片
build.ps1        编译程序
test.ps1         运行检查
README.txt       完整使用说明
VALIDATION.txt   首版验证记录
```
