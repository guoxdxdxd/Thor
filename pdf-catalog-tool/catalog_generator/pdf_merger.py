"""
PDF 合并模块
将前导页与新生成的产品页合并为最终 PDF。
"""
import fitz  # PyMuPDF


def merge_pdfs(front_doc: fitz.Document, product_pdf_bytes: bytes, output_path: str):
    """
    合并前导页文档和产品页 PDF 字节流，保存到 output_path。
    """
    product_doc = fitz.open(stream=product_pdf_bytes, filetype="pdf")
    front_doc.insert_pdf(product_doc)
    total_pages = front_doc.page_count
    front_doc.save(output_path, deflate=True, garbage=4)
    product_doc.close()
    front_doc.close()
    print(f"  最终 PDF 已保存: {output_path} (共 {total_pages} 页)")
