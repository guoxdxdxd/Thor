"""
Excel 产品数据读取模块
读取 Excel 中的产品数据，按分类分组，并计算分页。
"""
from dataclasses import dataclass, field
from collections import OrderedDict
from openpyxl import load_workbook


@dataclass
class Product:
    category_l1: str          # 一级分类
    category_l2: str          # 二级分类
    category_l3: str          # 三级分类
    code: str                 # 商品编码
    name: str                 # 商品名称
    image_url: str            # 图片网络路径


@dataclass
class ProductPage:
    """一页产品数据，包含标题栏信息和最多 rows*cols 个产品"""
    category_l1: str
    category_l3: str
    products: list[Product] = field(default_factory=list)


def read_products(excel_path: str) -> list[Product]:
    wb = load_workbook(excel_path, read_only=True, data_only=True)
    ws = wb.active

    header_map = {}
    products = []

    for row_idx, row in enumerate(ws.iter_rows(values_only=True), start=1):
        if row_idx == 1:
            for col_idx, cell_val in enumerate(row):
                if cell_val:
                    header_map[str(cell_val).strip()] = col_idx
            continue

        if all(c is None for c in row):
            continue

        def get(name):
            idx = header_map.get(name)
            if idx is not None and idx < len(row):
                val = row[idx]
                return str(val).strip() if val is not None else ""
            return ""

        products.append(Product(
            category_l1=get("一级分类"),
            category_l2=get("二级分类"),
            category_l3=get("三级分类"),
            code=get("商品编码"),
            name=get("商品名称"),
            image_url=get("图片路径"),
        ))

    wb.close()
    return products


def group_into_pages(products: list[Product], rows: int = 4, cols: int = 4) -> list[ProductPage]:
    """
    按 (一级分类, 三级分类) 分组，每组内每 rows*cols 个产品生成一页。
    保持 Excel 中出现的原始顺序。
    """
    per_page = rows * cols
    grouped: OrderedDict[tuple[str, str], list[Product]] = OrderedDict()

    for p in products:
        key = (p.category_l1, p.category_l3)
        if key not in grouped:
            grouped[key] = []
        grouped[key].append(p)

    pages = []
    for (l1, l3), items in grouped.items():
        for i in range(0, len(items), per_page):
            chunk = items[i:i + per_page]
            pages.append(ProductPage(
                category_l1=l1,
                category_l3=l3,
                products=chunk,
            ))

    return pages
