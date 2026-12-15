# 摘星 StarQuest

【PICO Space Program 参赛作品】

桥工说，桥掉了一截。拿起黄铜缩放灯，照向另一只手摊开的掌心。街道缩回桌面，刚才还跨不过去的断桥，变成了你两根手指就能捏起的一段铁桁架。

Questant 为 PICO 制作的坐姿互动叙事游戏。在小镇和巨人两个尺度间穿行，帮居民搭桥、操作黄铜手轮与红旗机关，在照相馆把星图底片对齐，再去轨道上拦截小行星。回到镇上，可以在南台、西廊、东廊、北市四处停留，仰望流星雨。

## 体验 1.1.0

从 [GitHub Release](https://github.com/valerioli/starquest/releases/tag/v1.1.0) 下载 `StarQuest-1.1.0.apk`。包名 `com.starquest.prototype`，内部编号 24。请打开手部追踪，坐在身前有活动空间的位置。捏合抓取，跟随工位提示移动，松手安装。片尾出现选项后可以切换观景点、重玩或结束。

本次重做了主要工位的道具和动作反馈，调整了说话角色的表情与口型、缩放过渡和小行星碎片效果。设备追踪、双眼相机及原有手势继续使用 PICO 路径。开发机回放和离线构建均不能替代最终头显测试。

## Android 工程

根目录为 Unity 6000.3.25f1 导出的 arm64 Android 工程。设置 JDK 17 和 Android SDK 路径，安装 SDK Platform 36 和 Build Tools 36.0.0。在仓库根目录使用自带的 Gradle Wrapper 构建。首次运行会下载 Gradle 9.3.1 并校验 SHA-256。Windows 下使用 gradlew.bat。

```sh
./gradlew assembleRelease --no-daemon --no-parallel --max-workers=2
```

- `launcher/` 和 `unityLibrary/` 包含启动资源、清单、Android 代码、XR 依赖和已编译的 IL2CPP 库。仓库不含开发者签名密钥。自行构建使用本地调试证书，覆盖安装要检查签名。
- `packaging/stream/` 内 19 个二进制分片由 Gradle 按序复原为 `data.unity3d`，打包前校验 `packaging/stream.sha256`。请完整获取仓库文件。
- `Game/Assets/StarQuest/` 为游戏 C# 源码、着色器和编辑器脚本，`Game/Import/` 记录道具纹理导入策略。这里提供的是可直接打包的 Android 导出工程和游戏代码。原始美术工程、Unity 编辑器缓存与第三方素材母版不在仓库中。改动 C# 后需要在具备相应资产的 Unity 工程重新导出。根目录的早期初始化脚本不参与本版构建。

## 许可与致谢

原创代码许可见 [LICENSE](LICENSE)。Unity、PICO SDK、第三方依赖及其资源遵循各自许可。发行内容中的影像、配音和美术素材授权独立于源码许可。夜景采用 Greg Zaal 的 [Dikhololo Night](https://polyhaven.com/a/dikhololo_night)（[CC0](https://polyhaven.com/license)）。轨道场景星图来自 [NASA/Goddard Space Flight Center Scientific Visualization Studio](https://science.nasa.gov/svs/deep-star-maps/)，参见 [NASA 媒体使用说明](https://www.nasa.gov/nasa-brand-center/images-and-media/)。
