#!/usr/bin/env python3
"""
PDF 产品宣传册生成器 — 主入口
用法:
    python generate.py                          # 使用默认 config.yaml
    python generate.py --config my_config.yaml  # 使用自定义配置
    python generate.py --pdf input.pdf --excel data.xlsx --output result.pdf
"""
import argparse
import os
import sys
import time

import yaml

from catalog_generator.data_reader import read_products, group_into_pages
from catalog_generator.image_downloader import ImageDownloader
from catalog_generator.pdf_splitter import extract_front_pages, get_page_dimensions
from catalog_generator.page_renderer import PageRenderer
from catalog_generator.pdf_merger import merge_pdfs


def load_config(config_path: str) -> dict:
    with open(config_path, "r", encoding="utf-8") as f:
        return yaml.safe_load(f)


def main():
    parser = argparse.ArgumentParser(description="PDF 产品宣传册生成器")
    parser.add_argument("--config", default="config.yaml", help="配置文件路径")
    parser.add_argument("--pdf", help="原始 PDF 路径（覆盖配置文件）")
    parser.add_argument("--excel", help="Excel 文件路径（覆盖配置文件）")
    parser.add_argument("--output", help="输出 PDF 路径（覆盖配置文件）")
    parser.add_argument("--front-pages", type=int, help="前导页数量（覆盖配置文件）")
    args = parser.parse_args()

    config = load_config(args.config)

    if args.pdf:
        config["paths"]["original_pdf"] = args.pdf
    if args.excel:
        config["paths"]["excel_file"] = args.excel
    if args.output:
        config["paths"]["output_pdf"] = args.output
    if args.front_pages:
        config["front_pages"]["end_page"] = args.front_pages

    pdf_path = config["paths"]["original_pdf"]
    excel_path = config["paths"]["excel_file"]
    output_path = config["paths"]["output_pdf"]
    end_page = config["front_pages"]["end_page"]

    if not os.path.exists(pdf_path):
        print(f"[ERROR] 原始 PDF 不存在: {pdf_path}")
        sys.exit(1)
    if not os.path.exists(excel_path):
        print(f"[ERROR] Excel 文件不存在: {excel_path}")
        sys.exit(1)

    os.makedirs(os.path.dirname(output_path) or ".", exist_ok=True)

    t0 = time.time()

    # --- Step 1: 读取原始 PDF 页面尺寸 ---
    print(f"[1/5] 读取原始 PDF 页面信息...")
    pw, ph = get_page_dimensions(pdf_path)
    config["product_page"]["page_width"] = pw
    config["product_page"]["page_height"] = ph
    print(f"  页面尺寸: {pw:.1f} x {ph:.1f} pt ({pw/72*25.4:.0f} x {ph/72*25.4:.0f} mm)")

    # --- Step 2: 读取 Excel ---
    print(f"[2/5] 读取 Excel 产品数据: {excel_path}")
    products = read_products(excel_path)
    print(f"  共读取 {len(products)} 个产品")

    rows = config["product_page"]["rows"]
    cols = config["product_page"]["columns"]
    pages = group_into_pages(products, rows=rows, cols=cols)
    print(f"  分组后共 {len(pages)} 页产品页")

    for i, pg in enumerate(pages):
        print(f"    第{i+1}页: [{pg.category_l1}] / [{pg.category_l3}] — {len(pg.products)} 个产品")

    # --- Step 3: 下载产品图片 ---
    print(f"[3/5] 下载产品图片...")
    dl_cfg = config["product_page"].get("image_download", {})
    downloader = ImageDownloader(
        cache_dir=dl_cfg.get("cache_dir", "cache/images"),
        timeout=dl_cfg.get("timeout", 15),
        max_retries=dl_cfg.get("max_retries", 2),
    )
    all_urls = [p.image_url for p in products]
    image_cache = downloader.batch_download(all_urls)
    ok_count = sum(1 for v in image_cache.values() if v is not None)
    print(f"  图片下载完成: {ok_count}/{len(set(all_urls))} 成功")

    # --- Step 4: 提取前导页 ---
    print(f"[4/5] 提取前导页 (第1-{end_page}页)...")
    front_doc = extract_front_pages(pdf_path, end_page)
    print(f"  前导页提取完成: {front_doc.page_count} 页")

    # --- Step 5: 渲染产品页 & 合并 ---
    print(f"[5/5] 渲染产品页并合并...")
    renderer = PageRenderer(config)
    product_pdf_bytes = renderer.render_pages(pages, image_cache)
    merge_pdfs(front_doc, product_pdf_bytes, output_path)

    elapsed = time.time() - t0
    print(f"\n✓ 完成！耗时 {elapsed:.1f}s，输出: {output_path}")


if __name__ == "__main__":
    main()
