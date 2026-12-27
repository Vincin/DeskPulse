# 音画引擎

采集与渲染各自独立，由 [应用](../app/index.md) 调度。

| 场景 | 源码路径 | 关键符号 | 手动验证 |
| --- | --- | --- | --- |
| 默认输出与采样 | src/Audio.cs | Audio.Capture、DefaultDevice | 播放、静音、切换设备 |
| 加窗 FFT 与分频衰减 | src/Spectrum.cs | Spectrum.Transform、Analyze | 比较不同音高 |
| GPU 资源及帧回读 | src/Gpu.cs | Gpu.Render、Com.Method | 观察画面和资源占用 |
| 极光与火焰配色 | src/Gpu.cs、src/aurora.hlsl | Gpu.Render、palette、curtainColor、fireColors、flameLight、sparkLight | 对比默认色和四套新配色，观察光幕渐变、焰尖和火星 |
| 折叠光幕、光密度和渐变 | src/aurora.hlsl | Pixel、aurora、sheetDepth、segmentDensity、limitedLift、localEnergy、curtainColor | 比较静音和音乐下的下沿起伏、褶皱和局部形变 |
| 火焰与火星 | src/aurora.hlsl | firePixel、flameLight、turbulence、sparkLight | 切换特效，观察静音和音乐下的焰舌与火星 |
| 音频额外升高量 | src/Gpu.cs、src/aurora.hlsl | Gpu.Render、flameJump、flameLight | 固定灵敏度，对比 0%、100%、150% |
| 柴火声合成 | src/FireSynth.cs | FireSynth.Fill、Ignite | 听辨燃烧底声与随机爆裂 |
| 音效播放和淡出 | src/FireOutput.cs | Audio.FireOutput、Play、SetVolume | 调节音量、暂停、切换设备 |
| 播放声音突变检测 | src/Audio.cs、src/Controls.cs | BurstDetector.Push、Audio.PublishBurst、Audio.TakeBurst、Frame | 对比连续鼓点、持续音、静音和设备切换 |
| 天气参数与连续闪电 | src/Storm.cs、src/Gpu.cs | Storm.WriteFrame、Schedule、WriteStrikes、Gpu.Render | 对比三种模式、连续起闪与余辉 |
| 云内起点定位 | src/Storm.cs、src/Gpu.cs、src/aurora.hlsl | Storm.Place、PrepareRain、RainSource、cloudField | 对比无云、有云无雨和斜雨下的闪电根部 |
| 体积云聚散与透光 | src/aurora.hlsl | cloudCover、volumeNoise、cloudField、cloudFlash | 在 12% 高度、55% 厚度下观察云层聚散、薄边透光及厚云遮挡 |
| 云量与降雨来源 | src/Gpu.cs、src/aurora.hlsl | PrepareRain、RainSource、windSlope、rainAt | 对比无风和斜雨，云量归零时检查雨雾与水花 |
| 雨幕、碰撞和照明 | src/aurora.hlsl | stormPixel、rainVariation、rainSheet、impacts、discharge、strikeReflection | 观察近景落点、局部照明与余光 |
