# 神秘洗牌测试记录

手册 v1.1.1 测试版沿用 v1.0.3（be968543）的游戏数据。实况采集只在用户主动启用后进行。下列验证使用公开录像和程序生成的模拟帧，无需登录 Steam 或打开游戏。

## 早期四局回归

每个样本按时间顺序送入和手册相同的 `ShuffleEngine`，只使用选箱前的画面做预测。通过首帧奖励、每轮交换位置、结算聊天记录和未开箱奖励核对终态。前两局有 3 格被部分遮挡，按换位轨迹复核。每次回放均检查 7 轮，每轮 10 对换位，最终核对 12 枚大金币和 1 颗生命。

| 样本 | 输入尺寸 | 每秒帧数 | 一致的交换对 | 一致的目标位置 |
| --- | --- | ---: | ---: | ---: |
| [01 · B 站](https://www.bilibili.com/video/BV13qkSzJEdh/?t=1475) | 768 × 480 | 30 | 70 / 70 | 13 / 13 |
| [02 · B 站](https://www.bilibili.com/video/BV17NUGzMEec/?t=1396) | 852 × 480 | 30 | 70 / 70 | 13 / 13 |
| [03 · B 站，视频有加速](https://www.bilibili.com/video/BV1pLCZz8EzU/?t=776) | 852 × 480 | 30 | 70 / 70 | 13 / 13 |
| [04 · RuTube](https://rutube.ru/video/a877272f2ff35f0fef0425caa78ed3a9/?t=1614) | 1280 × 720 | 60 | 70 / 70 | 13 / 13 |

早期四局参与了视角和颜色校准。在原帧率下，两版都标全了四局的目标。统一降到每秒 24 帧后，新版在第 3 段加速录像的第六轮停止标记。

## 追加验证

以下 12 局用于排查 v1.1.0 的问题。末尾 6 局为本次新增的不同对局，new1 至 new5 在第一版改动后首次测试，完整识别局数由 2 增至 4。后续使用 new3 研究红心和换位遮挡，用 new4 检查亮奖记录的时间范围。new6 为最终构建前未用于调参的英文界面录像。两段俄语录像来自同一场直播，不同对局也可能来自同一主播。

| 录像与标注编号 | 尺寸 | 帧率 | 旧版 | 新版 | 新版降至 24 帧 |
| --- | --- | ---: | ---: | ---: | ---: |
| [cn1 · 破晓晨星](https://www.bilibili.com/video/BV1GnCmzjEk7/?t=1504) | 852 × 480 | 30 | 13/13 | 13/13 | 13/13 |
| [cn2 · 虚无之灵](https://www.bilibili.com/video/BV1SdCXzoEzh/?t=1439) | 852 × 480 | 30 | 12/13 | 13/13 | 13/13 |
| [cn3 · 狙击手](https://www.bilibili.com/video/BV1bTyFzCEyw/?t=1559) | 852 × 480 | 30 | 13/13 | 13/13 | 13/13 |
| [cn4 · 朗戈](https://www.bilibili.com/video/BV1erCtzcE7P/?t=1656) | 852 × 480 | 30 | 12/13 | 13/13 | 13/13 |
| [cn5 · 巨魔战将](https://www.bilibili.com/video/BV15aUFzwEoP/?t=1385) | 852 × 480 | 30 | 中断 | 13/13 | 13/13 |
| [extra1 · 米拉娜 · 第 1 集](https://www.bilibili.com/video/BV13SywzXESt/?p=1&t=1378) | 768 × 480 | 30 | 13/13 | 13/13 | 13/13 |
| [extra2 · 裂魂人 · 第 3 集](https://www.bilibili.com/video/BV13SywzXESt/?p=3&t=1421) | 768 × 480 | 30 | 13/13 | 13/13 | 13/13 |
| [extra3 · 风行者](https://www.bilibili.com/video/BV1bRCEz8E4p/?p=1&t=1484) | 852 × 480 | 30 | 13/13 | 13/13 | 13/13 |
| [extra4 · 伐木机](https://www.bilibili.com/video/BV1cACfztE7m/?p=1&t=1681) | 852 × 480 | 30 | 中断 | 13/13 | 13/13 |
| [extra5 · 速通录像](https://www.bilibili.com/video/BV1tnkZzAEcq/?p=1&t=885) | 852 × 480 | 29.97 | 13/13 | 13/13 | 13/13 |
| [ru1 · 俄语直播 A](https://rutube.ru/video/39faaadca31f8e0794517a15e25d7cc7/?t=11092) | 1280 × 720 | 60 | 未启动 | 13/13 | 13/13 |
| [ru2 · 俄语直播 B](https://rutube.ru/video/39faaadca31f8e0794517a15e25d7cc7/?t=4800) | 1280 × 720 | 60 | 未启动 | 13/13 | 13/13 |
| [new1 · 巨魔战将](https://www.bilibili.com/video/BV1h7C1z6E1Z/?t=1324) | 852 × 480 | 30 | 13/13 | 13/13 | 13/13 |
| [new2 · 破晓晨星](https://www.bilibili.com/video/BV1JrCoz9EhP/?t=1346) | 852 × 480 | 30 | 中断 | 13/13 | 13/13 |
| [new3 · 熊战士](https://www.bilibili.com/video/BV133yPztEFF/?t=1655) | 852 × 480 | 30 | 中断 | 13/13 | 12/13 |
| [new4 · 祈求者（虚拟主播）](https://www.bilibili.com/video/BV1MfCazNEZS/?t=1276) | 640 × 360 | 29.997 | 13/13 | 13/13 | 13/13 |
| [new5 · 朗戈](https://www.bilibili.com/video/BV1jAkxzxE5T/?t=1702) | 852 × 480 | 30 | 12/13 | 13/13 | 13/13 |
| [new6 · 虚无之灵（英文）](https://www.bilibili.com/video/BV1tTkQzmEqv/?t=1319) | 640 × 360 | 29.97 | 13/13 | 13/13 | 13/13 |

按原帧率和手册取样节奏回放共 22 局，v1.1.0 完整标出 13 局，正确标记 205 个目标。v1.1.1 完整标出 22 局，264 枚大金币、22 颗生命和 1,540 对换位均与参考标注一致。原帧率逐帧输入的结果相同。降至 24 帧时有 20 局标全，new3 漏一枚金币，早期第 3 局中断。三个模式都没有观察到错误标记。测试使用同一批材料，不能合并为 66 局。部分未看见的奖励按轨迹推算，数据不能用于估算实战准确率。

## 实现思路

参考 [ByteTrack 的低置信度二次关联](https://github.com/FoundationVision/ByteTrack)和[最大权匹配](https://networkx.org/documentation/stable/reference/algorithms/generated/networkx.algorithms.matching.max_weight_matching.html)的公开原理。手册不依赖这两个项目的代码、模型或运行库。

* 在正常亮度的证据不足时，连续检查饱和金色，再尝试灰紫色箱盖。转场结束后如果重新出现普通亮奖信号，清空上一套颜色标准的投票。
* 在 11 秒的亮奖超时内保留每次有效读数，复核第一排被提示条遮挡的金币和转动的红心。不会仅凭缺少的数量补奖励。
* 用动态规划匹配整盘相邻交换。仅有九对明确匹配时，查找唯一符合离位、经过中点和回座条件的弱候选。若证据不足，跳过相关格子或结束本局。

## 本机检查

`--verify` 在隔离存档里运行手册检查，额外模拟 6 局 144 格，覆盖黑屏、采集时序中断、页面切换和停止。单独的屏幕外 WPF 测试验证了 1280 × 720 提示层的尺寸、鼠标穿透样式、非激活状态和隐藏。尚未在前台 Dota 2 游戏窗口内验证实际捕获、快捷键冲突、不同显示器缩放或游戏覆盖层兼容性。

## 回放复核

`match01.txt` 到 `match04.txt` 是参考标注，每行一轮，格子按从上到下、从左到右编号 1 至 24。新增录像同理，按表格编号使用对应的文本文件，例如 new4.txt。最后一行中 G 表示大金币，H 表示生命，点号表示其他。标注及回放工具独立于应用，均不打包进程序。测试不附带第三方录像。

在源码根目录使用 PowerShell 7.4 或更高版本和本地 FFmpeg。准备一段从亮奖前开始、包含完整七轮换位的录像，下面以第一局为例。复核其他局时按表调整分辨率、帧率和标注文件。省略标注文件可以只输出预测。末尾的 --paced 模拟手册等待时至少 110 毫秒、亮奖后至少 16 毫秒的采样间隔。去掉它则逐帧输入。

```powershell
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /optimize+ /codepage:65001 /out:ShuffleReplay.exe .\tests\ShuffleReplay.cs .\ShuffleEngine.cs
ffmpeg -loglevel error -i .\match01.mp4 -vf 'fps=30,scale=768:480:flags=neighbor' -pix_fmt bgra -f rawvideo - | .\ShuffleReplay.exe 768 480 30 .\tests\match01.txt --paced
```

输出中的 `mismatches` 记录与参考标注不同的轮次数及终态差异。未完成跟踪或核对失败时程序返回非零值。

当输出的问号落在非目标格时也表示没有标记，落在金币或生命上则算漏标。以下两套无视频测试覆盖 16 个亮奖场景及 18 个换位场景。

```powershell
foreach ($name in 'RevealChecks','MotionChecks') {
    & $csc /nologo /optimize+ /codepage:65001 "/out:$name.exe" ".\tests\$name.cs" .\ShuffleEngine.cs
    if ($LASTEXITCODE -ne 0) { throw "Compile failed" }
    & ".\$name.exe"
    if ($LASTEXITCODE -ne 0) { throw "Test failed" }
}
```
