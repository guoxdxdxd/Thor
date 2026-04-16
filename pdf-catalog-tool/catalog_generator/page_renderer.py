"""
产品页渲染模块（核心）
使用 ReportLab 精确绘制 4×4 网格产品页，含分类标题栏。
"""
import os
from io import BytesIO
from reportlab.lib.units import mm
from reportlab.lib.utils import ImageReader
from reportlab.pdfgen.canvas import Canvas
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from PIL import Image as PILImage

from .data_reader import ProductPage


def _rgb(color_list: list[int]) -> tuple[float, float, float]:
    return color_list[0] / 255.0, color_list[1] / 255.0, color_list[2] / 255.0


def _find_system_font() -> str | None:
    """尝试在系统中查找可用的中文字体文件"""
    candidates = [
        "/usr/share/fonts/truetype/noto/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/noto-cjk/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/google-noto-cjk/NotoSansCJK-Regular.ttc",
        "/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc",
        "/usr/share/fonts/wqy-zenhei/wqy-zenhei.ttc",
        "/usr/share/fonts/truetype/wqy/wqy-microhei.ttc",
        "/usr/share/fonts/truetype/droid/DroidSansFallbackFull.ttf",
        "/System/Library/Fonts/PingFang.ttc",
        "/System/Library/Fonts/STHeiti Light.ttc",
        "C:/Windows/Fonts/msyh.ttc",
        "C:/Windows/Fonts/simhei.ttf",
    ]
    for path in candidates:
        if os.path.exists(path):
            return path
    return None


class PageRenderer:
    def __init__(self, config: dict):
        pc = config["product_page"]
        self.page_w = pc["page_width"]
        self.page_h = pc["page_height"]
        self.cols = pc["columns"]
        self.rows = pc["rows"]

        self.ml = pc["margin_left"]
        self.mr = pc["margin_right"]
        self.mt = pc["margin_top"]
        self.mb = pc["margin_bottom"]

        self.hdr = pc["header"]
        self.cell_cfg = pc["cell"]
        self.img_cfg = pc.get("image_download", {})

        self._register_font(config)

    def _register_font(self, config: dict):
        font_path = config["paths"].get("font_file", "")
        if not font_path:
            font_path = _find_system_font()
        if not font_path or not os.path.exists(font_path):
            print("[WARN] 未找到中文字体，将尝试下载 Noto Sans SC...")
            font_path = self._download_fallback_font()

        if font_path and os.path.exists(font_path):
            try:
                pdfmetrics.registerFont(TTFont("CJK", font_path))
                self.font_name = "CJK"
                print(f"  字体已注册: {font_path}")
                return
            except Exception as e:
                print(f"[WARN] 字体注册失败: {e}")

        self.font_name = "Helvetica"
        print("[WARN] 使用 Helvetica 回退字体（中文可能无法显示）")

    def _download_fallback_font(self) -> str | None:
        """下载 Noto Sans SC 作为后备字体"""
        import requests
        font_dir = "cache/fonts"
        os.makedirs(font_dir, exist_ok=True)
        dest = os.path.join(font_dir, "NotoSansSC-Regular.ttf")
        if os.path.exists(dest):
            return dest
        url = "https://github.com/googlefonts/noto-cjk/raw/main/Sans/OTF/SimplifiedChinese/NotoSansSC-Regular.otf"
        try:
            print(f"  正在下载字体: {url}")
            resp = requests.get(url, timeout=60)
            resp.raise_for_status()
            with open(dest, "wb") as f:
                f.write(resp.content)
            print(f"  字体下载完成: {dest}")
            return dest
        except Exception as e:
            print(f"[WARN] 字体下载失败: {e}")
            return None

    def render_pages(self, pages: list[ProductPage], image_cache: dict[str, str | None]) -> bytes:
        """渲染所有产品页，返回 PDF 字节流"""
        buf = BytesIO()
        c = Canvas(buf, pagesize=(self.page_w, self.page_h))

        for page_data in pages:
            self._draw_page(c, page_data, image_cache)
            c.showPage()

        c.save()
        return buf.getvalue()

    def _draw_page(self, c: Canvas, page: ProductPage, image_cache: dict):
        content_w = self.page_w - self.ml - self.mr
        header_total_h = self.hdr["primary_height"] + self.hdr["secondary_height"]
        content_h = self.page_h - self.mt - self.mb - header_total_h
        cell_w = content_w / self.cols
        cell_h = content_h / self.rows

        y_top = self.page_h - self.mt

        # --- 一级分类标题栏 ---
        pri_h = self.hdr["primary_height"]
        c.setFillColorRGB(*_rgb(self.hdr["primary_bg_color"]))
        c.rect(self.ml, y_top - pri_h, content_w, pri_h, fill=1, stroke=0)
        c.setFillColorRGB(*_rgb(self.hdr["font_color"]))
        c.setFont(self.font_name, self.hdr["primary_font_size"])
        c.drawString(self.ml + 10, y_top - pri_h + (pri_h - self.hdr["primary_font_size"]) / 2 + 2,
                      page.category_l1)

        # --- 三级分类标题栏 ---
        sec_h = self.hdr["secondary_height"]
        sec_y = y_top - pri_h - sec_h
        c.setFillColorRGB(*_rgb(self.hdr["secondary_bg_color"]))
        c.rect(self.ml, sec_y, content_w, sec_h, fill=1, stroke=0)
        c.setFillColorRGB(*_rgb(self.hdr["font_color"]))
        c.setFont(self.font_name, self.hdr["secondary_font_size"])
        c.drawString(self.ml + 10, sec_y + (sec_h - self.hdr["secondary_font_size"]) / 2 + 2,
                      page.category_l3)

        # --- 产品网格 ---
        grid_top = sec_y
        for idx, product in enumerate(page.products):
            row = idx // self.cols
            col = idx % self.cols
            x = self.ml + col * cell_w
            y = grid_top - (row + 1) * cell_h
            self._draw_cell(c, x, y, cell_w, cell_h, product, image_cache)

    def _draw_cell(self, c: Canvas, x: float, y: float, w: float, h: float,
                   product, image_cache: dict):
        cfg = self.cell_cfg
        pad = cfg["padding"]
        bw = cfg["border_width"]

        # 边框
        c.setStrokeColorRGB(*_rgb(cfg["border_color"]))
        c.setLineWidth(bw)
        c.rect(x, y, w, h, fill=0, stroke=1)

        inner_w = w - 2 * pad
        inner_h = h - 2 * pad
        img_h = inner_h * cfg["image_ratio"]
        text_h = inner_h - img_h

        # --- 图片区域 ---
        img_x = x + pad
        img_y = y + pad + text_h
        img_path = image_cache.get(product.image_url)

        if img_path and os.path.exists(img_path):
            try:
                self._draw_image_fitted(c, img_path, img_x, img_y, inner_w, img_h)
            except Exception:
                self._draw_placeholder(c, img_x, img_y, inner_w, img_h)
        else:
            self._draw_placeholder(c, img_x, img_y, inner_w, img_h)

        # --- 文字区域 ---
        text_x = x + pad
        text_top = y + pad + text_h

        name_y = text_top - cfg["name_font_size"] - 2
        c.setFillColorRGB(*_rgb(cfg["name_color"]))
        c.setFont(self.font_name, cfg["name_font_size"])
        display_name = self._truncate_text(product.name, cfg["name_font_size"], inner_w)
        c.drawString(text_x, name_y, display_name)

        code_y = name_y - cfg["code_font_size"] - 3
        c.setFillColorRGB(*_rgb(cfg["code_color"]))
        c.setFont(self.font_name, cfg["code_font_size"])
        c.drawString(text_x, code_y, product.code)

    def _draw_image_fitted(self, c: Canvas, img_path: str,
                           x: float, y: float, box_w: float, box_h: float):
        """在给定区域内等比缩放绘制图片（居中）"""
        pil_img = PILImage.open(img_path)
        iw, ih = pil_img.size
        scale = min(box_w / iw, box_h / ih)
        draw_w = iw * scale
        draw_h = ih * scale
        offset_x = x + (box_w - draw_w) / 2
        offset_y = y + (box_h - draw_h) / 2
        c.drawImage(ImageReader(pil_img), offset_x, offset_y, draw_w, draw_h,
                    preserveAspectRatio=True, mask="auto")

    def _draw_placeholder(self, c: Canvas, x: float, y: float, w: float, h: float):
        """绘制图片占位矩形"""
        ph_color = self.img_cfg.get("placeholder_color", [240, 240, 240])
        c.setFillColorRGB(*_rgb(ph_color))
        c.rect(x, y, w, h, fill=1, stroke=0)
        c.setFillColorRGB(0.6, 0.6, 0.6)
        c.setFont(self.font_name, 8)
        c.drawCentredString(x + w / 2, y + h / 2 - 4, "暂无图片")

    def _truncate_text(self, text: str, font_size: float, max_width: float) -> str:
        """粗略截断过长文本（基于字符宽度估算）"""
        avg_char_w = font_size * 0.55
        max_chars = int(max_width / avg_char_w)
        if len(text) <= max_chars:
            return text
        return text[:max_chars - 1] + "…"
