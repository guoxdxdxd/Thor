#!/usr/bin/env python3
"""
可行性验证脚本
自动生成模拟数据（PDF + Excel），然后运行完整生成流程。
无需任何外部文件即可验证方案可行性。
"""
import os
import fitz  # PyMuPDF
from openpyxl import Workbook
from reportlab.pdfgen.canvas import Canvas
from reportlab.lib.pagesizes import A4


def create_mock_pdf(path: str, num_pages: int = 9):
    """创建模拟前导页 PDF"""
    os.makedirs(os.path.dirname(path) or ".", exist_ok=True)
    c = Canvas(path, pagesize=A4)
    w, h = A4
    titles = [
        "封面", "目录 CONTENTS", "公司简介",
        "服务能力", "资质荣誉", "公司环境",
        "合作伙伴", "服务网络", "客户案例",
    ]
    for i in range(num_pages):
        c.setFillColorRGB(0.9, 0.1, 0.1)
        c.rect(0, h - 100, w, 100, fill=1)
        c.setFillColorRGB(1, 1, 1)
        c.setFont("Helvetica-Bold", 28)
        title = titles[i] if i < len(titles) else f"Page {i+1}"
        c.drawCentredString(w / 2, h - 65, title)

        c.setFillColorRGB(0.3, 0.3, 0.3)
        c.setFont("Helvetica", 12)
        c.drawCentredString(w / 2, h / 2, f"[ Front page {i+1} - Placeholder content ]")

        c.setFont("Helvetica", 9)
        c.setFillColorRGB(0.5, 0.5, 0.5)
        c.drawCentredString(w / 2, 30, f"Page {i+1}")
        c.showPage()
    c.save()
    print(f"  Mock PDF created: {path} ({num_pages} pages)")


def create_mock_excel(path: str):
    """创建模拟产品 Excel 数据"""
    os.makedirs(os.path.dirname(path) or ".", exist_ok=True)
    wb = Workbook()
    ws = wb.active
    ws.title = "产品数据"
    ws.append(["一级分类", "二级分类", "三级分类", "商品编码", "商品名称", "图片路径"])

    categories = [
        ("办公设备", "打印设备", "激光打印机", "LP", 16),
        ("办公设备", "打印设备", "喷墨打印机", "IP", 16),
        ("办公耗材", "墨盒硒鼓", "硒鼓", "XG", 16),
        ("数码产品", "存储设备", "U盘", "UP", 16),
    ]

    for l1, l2, l3, prefix, count in categories:
        for i in range(1, count + 1):
            ws.append([
                l1, l2, l3,
                f"{prefix}-{i:04d}",
                f"{l3} 型号{chr(64+((i-1)//4)+1)}-{((i-1)%4)+1}",
                f"https://picsum.photos/seed/{prefix}{i}/200/200",
            ])

    wb.save(path)
    print(f"  Mock Excel created: {path} ({sum(c[4] for c in categories)} products)")


def main():
    print("=" * 60)
    print("  PDF 产品宣传册生成器 — 可行性验证")
    print("=" * 60)

    mock_pdf = "test_data/mock_original.pdf"
    mock_excel = "test_data/mock_products.xlsx"
    output_pdf = "test_data/output_demo.pdf"

    print("\n[Step 1] 生成模拟数据...")
    create_mock_pdf(mock_pdf)
    create_mock_excel(mock_excel)

    print("\n[Step 2] 运行完整生成流程...")
    import sys
    os.system(
        f'{sys.executable} generate.py '
        f'--pdf "{mock_pdf}" '
        f'--excel "{mock_excel}" '
        f'--output "{output_pdf}" '
        f'--front-pages 9'
    )

    print("\n[Step 3] 验证输出...")
    if os.path.exists(output_pdf):
        doc = fitz.open(output_pdf)
        print(f"  ✓ 输出 PDF 存在: {output_pdf}")
        print(f"  ✓ 总页数: {doc.page_count} (前导页 9 + 产品页 {doc.page_count - 9})")
        for i in range(doc.page_count):
            pg = doc[i]
            print(f"    第{i+1}页: {pg.rect.width:.0f} x {pg.rect.height:.0f} pt")
        doc.close()
        print(f"\n  ✓ 可行性验证通过!")
    else:
        print(f"  ✗ 输出 PDF 不存在，生成失败!")
        return 1

    return 0


if __name__ == "__main__":
    exit(main())
