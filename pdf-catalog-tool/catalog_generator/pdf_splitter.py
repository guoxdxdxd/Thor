"""
PDF 拆分模块
从原始 PDF 提取前导页（公司介绍部分）。
"""
import fitz  # PyMuPDF


def extract_front_pages(pdf_path: str, end_page: int) -> fitz.Document:
    """
    提取 PDF 的前 end_page 页（1-indexed），返回新的 fitz.Document。
    例如 end_page=9 表示提取第1-9页。
    """
    src = fitz.open(pdf_path)
    dst = fitz.open()
    dst.insert_pdf(src, from_page=0, to_page=end_page - 1)
    src.close()
    return dst


def get_page_dimensions(pdf_path: str, page_index: int = 0) -> tuple[float, float]:
    """获取指定页的 (宽, 高)，单位为点 (1pt = 1/72 inch)。"""
    doc = fitz.open(pdf_path)
    page = doc[page_index]
    rect = page.rect
    doc.close()
    return rect.width, rect.height
