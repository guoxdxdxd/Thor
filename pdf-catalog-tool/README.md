# PDF 产品宣传册生成器

从 Excel 产品数据自动生成 PDF 产品宣传册的产品页，并与原始 PDF 的前导页（公司介绍）合并输出。

## 功能

- 读取原始 PDF，提取前导页（封面、目录、公司简介等）
- 读取 Excel 产品数据，按 **一级分类 + 三级分类** 自动分组分页
- 每页渲染 **4行 × 4列 = 16 个产品**（可配置）
- 自动下载网络图片并缓存到本地
- 分类标题栏自动填充（一级分类 + 三级分类）
- 前导页 + 产品页自动合并输出

## 目录结构

```
pdf-catalog-tool/
├── generate.py                 # 主入口
├── config.yaml                 # 配置文件
├── requirements.txt            # Python 依赖
├── test_demo.py                # 可行性验证脚本（无需外部文件）
├── catalog_generator/
│   ├── __init__.py
│   ├── data_reader.py          # Excel 数据读取 & 分组分页
│   ├── image_downloader.py     # 图片下载 & 缓存
│   ├── page_renderer.py        # 产品页渲染（ReportLab）
│   ├── pdf_splitter.py         # PDF 前导页提取
│   └── pdf_merger.py           # PDF 合并
├── input/                      # 放入原始 PDF 和 Excel
├── output/                     # 输出目录
└── cache/images/               # 图片缓存（自动创建）
```

## 安装

```bash
pip install -r requirements.txt
```

## Excel 格式要求

| 一级分类 | 二级分类 | 三级分类 | 商品编码 | 商品名称 | 图片路径 |
|---------|---------|---------|---------|---------|---------|
| 办公设备 | 打印设备 | 激光打印机 | LP-0001 | 激光打印机 A-1 | https://example.com/img1.jpg |
| 办公设备 | 打印设备 | 激光打印机 | LP-0002 | 激光打印机 A-2 | https://example.com/img2.jpg |
| ... | ... | ... | ... | ... | ... |

- 第一行为表头（必须包含上述 6 个列名）
- 同一个 `(一级分类, 三级分类)` 组合的产品应保证为 **16 的整数倍**
- 图片路径为可直接访问的网络 URL

## 使用方法

### 方式一：使用配置文件

1. 将原始 PDF 放入 `input/original.pdf`
2. 将 Excel 放入 `input/products.xlsx`
3. 根据需要调整 `config.yaml`
4. 运行：

```bash
python3 generate.py
```

### 方式二：命令行参数

```bash
python3 generate.py \
    --pdf path/to/original.pdf \
    --excel path/to/products.xlsx \
    --output path/to/output.pdf \
    --front-pages 9
```

### 快速验证（无需任何文件）

```bash
python3 test_demo.py
```

会自动生成模拟数据并运行完整流程，输出到 `test_data/output_demo.pdf`。

## 配置说明

`config.yaml` 中可调整的关键参数：

| 参数 | 说明 | 默认值 |
|------|------|--------|
| `front_pages.end_page` | 前导页数量 | 9 |
| `product_page.columns` | 每行产品数 | 4 |
| `product_page.rows` | 每页行数 | 4 |
| `product_page.header.primary_bg_color` | 一级分类标题栏背景色 | [0, 102, 204] |
| `product_page.header.secondary_bg_color` | 三级分类标题栏背景色 | [51, 51, 51] |
| `product_page.cell.image_ratio` | 图片占单元格高度比例 | 0.60 |
| `paths.font_file` | 中文字体路径（留空自动搜索） | 自动 |

## 输出示例

```
[1/5] 读取原始 PDF 页面信息...
  页面尺寸: 595.3 x 841.9 pt (210 x 297 mm)
[2/5] 读取 Excel 产品数据: input/products.xlsx
  共读取 64 个产品
  分组后共 4 页产品页
[3/5] 下载产品图片...
  图片下载完成: 64/64 成功
[4/5] 提取前导页 (第1-9页)...
  前导页提取完成: 9 页
[5/5] 渲染产品页并合并...
  最终 PDF 已保存: output/catalog_output.pdf (共 13 页)

✓ 完成！耗时 1.0s
```
