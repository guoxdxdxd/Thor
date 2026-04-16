"""
图片下载与缓存模块
从网络下载产品图片，支持本地缓存和失败占位。
"""
import hashlib
import os
from io import BytesIO
from PIL import Image
import requests


class ImageDownloader:
    def __init__(self, cache_dir: str = "cache/images", timeout: int = 15, max_retries: int = 2):
        self.cache_dir = cache_dir
        self.timeout = timeout
        self.max_retries = max_retries
        os.makedirs(cache_dir, exist_ok=True)

    def _url_to_cache_path(self, url: str) -> str:
        url_hash = hashlib.md5(url.encode()).hexdigest()
        ext = os.path.splitext(url.split("?")[0])[-1].lower()
        if ext not in (".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp"):
            ext = ".jpg"
        return os.path.join(self.cache_dir, f"{url_hash}{ext}")

    def download(self, url: str) -> str | None:
        """下载图片并返回本地缓存路径，失败返回 None"""
        if not url or not url.startswith(("http://", "https://")):
            return None

        cache_path = self._url_to_cache_path(url)
        if os.path.exists(cache_path):
            return cache_path

        for attempt in range(self.max_retries + 1):
            try:
                resp = requests.get(url, timeout=self.timeout, stream=True)
                resp.raise_for_status()
                img = Image.open(BytesIO(resp.content))
                img = img.convert("RGB")
                img.save(cache_path, "JPEG", quality=85)
                return cache_path
            except Exception as e:
                if attempt == self.max_retries:
                    print(f"  [WARN] 图片下载失败 ({attempt+1}/{self.max_retries+1}): {url} -> {e}")
                    return None

    def batch_download(self, urls: list[str], show_progress: bool = True) -> dict[str, str | None]:
        """批量下载，返回 {url: local_path_or_None}"""
        unique_urls = list(set(u for u in urls if u))
        result = {}
        total = len(unique_urls)

        for i, url in enumerate(unique_urls, 1):
            if show_progress and i % 20 == 0:
                print(f"  下载进度: {i}/{total}")
            result[url] = self.download(url)

        return result
