# 盲人辅助物品识别系统 (BlindAssist)

基于 WPF + MobileNetV2 ONNX 模型的盲人辅助物品识别桌面应用。

## 功能特性

- **实时摄像头预览** - 开启摄像头实时显示画面
- **空格键拍照识别** - 按下空格键拍照，自动识别物体
- **中文语音播报** - TTS 播报识别结果及物体位置（如"左前方有一个水杯"）
- **自定义物体训练** - 通过标注工具添加新物体样本，KNN 特征匹配识别
- **高对比度无障碍界面** - 大字体、大按钮、键盘全导航

## 系统要求

- Windows 10/11
- .NET 8.0 SDK
- 摄像头设备
- (可选) 中文 TTS 语音包

## 快速开始

### 1. 安装依赖

```bash
dotnet restore
```

### 2. 下载 ONNX 模型

从 ONNX Model Zoo 下载 MobileNetV2 模型文件：

下载地址：https://github.com/onnx/models/tree/main/validated/vision/classification/mobilenet

将 `mobilenetv2-7.onnx` 放入 `BlindAssist/Assets/Models/` 目录。

### 3. 运行

```bash
dotnet run --project BlindAssist
```

## 快捷键

| 按键 | 功能 |
|------|------|
| 空格 | 拍照识别 |
| F5 | 开关摄像头 |
| F1 | 打开标注工具 |
| F2 | 打开训练管理 |
| Esc | 停止语音播报 |

## 自定义物体训练流程

1. 打开 **训练管理** (F2)，添加新的物体类别（如 "water_cup" / "水杯"）
2. 打开 **标注工具** (F1)，从相机捕获或加载图片
3. 在图片上绘制包围框标注目标物体区域
4. 选择对应的物体类别，点击"提交训练样本"
5. 回到训练管理，点击"重新训练"
6. 建议每个物体至少提供 5-10 张不同角度的样本

## 技术架构

- **UI 框架**: WPF (.NET 8)
- **摄像头**: OpenCvSharp4
- **推理引擎**: Microsoft.ML.OnnxRuntime (MobileNetV2)
- **数据库**: SQLite (Microsoft.Data.Sqlite)
- **语音合成**: System.Speech (Windows TTS)
- **识别方式**: 
  - ImageNet 1000类标准分类
  - 自定义物体: MobileNetV2 特征提取 + KNN 余弦相似度匹配

## 项目结构

```
BlindAssist/
├── Models/          数据模型
├── ViewModels/      MVVM 视图模型
├── Views/           WPF 视图
├── Services/        核心服务（相机、推理、TTS、训练、数据库）
├── Helpers/         工具类（图像预处理、位置计算、KNN分类器）
├── Converters/      WPF 值转换器
├── Resources/       样式和标签资源
└── Assets/Models/   ONNX 模型文件
```
