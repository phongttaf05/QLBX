"""
Giả lập camera nhận diện & HIỂN THỊ NHIỀU BIỂN SỐ THEO THỜI GIAN THỰC từ YouTube trên Python.
- Chạy ĐƠN LẺ duy nhất 1 file (không cần import plate_service.py hay file ngoài nào khác).
- Đọc trực tiếp luồng YouTube bằng yt-dlp + OpenCV (KHÔNG tải video về máy).
- Vùng tìm kiếm (ROI) mặc định là toàn khung hình, từ (0, 0) đến (w, h).

Cài đặt thư viện cần thiết:
    pip install -U yt-dlp opencv-python numpy pillow "open-image-models[onnx]" fast-plate-ocr

Cách chạy:
    - Bấm Run trực tiếp trong VS Code (đã gắn sẵn YOUTUBE_URL và vùng ROI tối ưu),
      hoặc chạy qua terminal:
      python youtube_camera_sim.py "https://www.youtube.com/watch?v=AEBDs1V_nS8"

Phím tắt trên cửa sổ OpenCV:
    1       : 1/3 dưới khung hình, từ y = 2h/3 đến y = h
    2       : Đúng nửa dưới khung hình (0.00, 0.50, 1.00, 1.00)
    3       : Làn xe phía trước (0.15, 0.45, 0.85, 0.92) - phóng to tối đa xe gần
    4       : Toàn khung hình (tắt ROI) [Mặc định]
    r       : Tự kéo chuột chọn vùng ROI mới trực tiếp trên màn hình
    SPACE   : Tạm dừng / tiếp tục
    s       : Lưu ảnh crop toàn bộ biển số đang thấy
    q / ESC : Thoát
"""



import argparse
import hashlib
import os
import re
import shutil
import sys
import tempfile
import threading
import time
import uuid
from collections import deque
from dataclasses import dataclass, field
from functools import lru_cache
from pathlib import Path
from typing import Any
from urllib.request import urlopen

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from open_image_models.detection.core.base import DetectionResult

try:
    from fast_plate_ocr import LicensePlateRecognizer
except ImportError:  # pragma: no cover
    LicensePlateRecognizer = None

try:
    import easyocr
except ImportError:  # pragma: no cover
    easyocr = None


# ===========================================================================
# Cấu hình nhanh
# ===========================================================================

YOUTUBE_URL = "https://www.youtube.com/watch?v=AEBDs1V_nS8"

LOWER_THIRD_ROI = (0.0, 2 / 3, 1.0, 1.0)
DEFAULT_ROI = "full"
RECENT_PLATE_LIMIT = 8
DEFAULT_MIN_CONFIDENCE = 0.90

ROI_PRESETS: dict[str, tuple[str, tuple[float, float, float, float] | None]] = {
    "1": ("LOWER THIRD (Y = 2H/3 TO H)", LOWER_THIRD_ROI),
    "2": ("LOWER HALF (50%)", (0.00, 0.50, 1.00, 1.00)),
    "3": ("CENTER LANE (~33%)", (0.15, 0.45, 0.85, 0.92)),
    "4": ("FULL FRAME (100%)", None),
}

MODEL_VERSION = "yolo11n-fast-plate-ocr"
PLATE_MODEL_URL = "https://huggingface.co/morsetechlab/yolov11-license-plate-detection/resolve/0f8dc03/license-plate-finetune-v1n.onnx"
PLATE_MODEL_HASH = "693133a1db97a3ba1e90068986f80afb72c3fcddb681e57181a89a9a3dc351d6"
VEHICLE_MODEL_URL = "https://huggingface.co/unileon-robotics/YOLO11-ONNX/resolve/a7b7ac1/yolo11n.onnx"
VEHICLE_MODEL_HASH = "baeb4c1d6f3bb460689823cc2d40daa31e6156f2517fcd48aab0db9490d9f4e5"
VEHICLE_TYPES = {"car": "ô tô", "truck": "ô tô", "bus": "ô tô", "motorcycle": "xe máy"}
OCR_MODEL_NAME = "cct-s-v2-global-model"

_DETECTOR_CONF_THRESH = 0.25
_DIGIT_FIXES = str.maketrans("ODQILZBSG", "000112856")

# Kích thước biển số Việt Nam (cm)
_PLATE_SINGLE_W_CM = 47.0
_PLATE_SINGLE_H_CM = 12.0
_PLATE_TWO_W_CM = 20.0
_PLATE_TWO_H_CM = 28.0
_SINGLE_ROW_ASPECT_MIN = 2.5

_detector = None
_plate_ocr = None
_reader = None


@dataclass
class DetectedPlateInfo:
    plate_text: str
    confidence: float
    bounds: tuple[int, int, int, int]  # (x1, y1, x2, y2) theo tọa độ frame gốc
    is_valid_vn: bool = True
    crop_image: np.ndarray | None = None
    cropped_image_path: str | None = None


@dataclass
class FrameDetectionResult:
    plates: list[DetectedPlateInfo] = field(default_factory=list)
    processing_time_ms: int = 0
    timestamp: float = 0.0


# ===========================================================================
# 1. Nạp model AI (lazy singleton trên CPU)
# ===========================================================================

def _ocr_session_options():
    import onnxruntime as ort

    options = ort.SessionOptions()
    options.intra_op_num_threads = max(1, min(4, (os.cpu_count() or 2) // 2))
    options.add_session_config_entry("session.intra_op.allow_spinning", "0")
    return options


def _load_model_file(url: str, expected_hash: str) -> Path:
    path = Path(__file__).resolve().parents[2] / ".model-cache" / url.rsplit("/", 1)[-1]
    if path.is_file() and hashlib.sha256(path.read_bytes()).hexdigest() == expected_hash:
        return path

    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(dir=path.parent, delete=False) as temp:
        temp_path = Path(temp.name)
        try:
            with urlopen(url, timeout=30) as response:
                shutil.copyfileobj(response, temp)
            temp.close()
            if hashlib.sha256(temp_path.read_bytes()).hexdigest() != expected_hash:
                raise ValueError("Tệp ONNX không khớp mã SHA256 đã khai báo.")
            temp_path.replace(path)
        finally:
            temp.close()
            temp_path.unlink(missing_ok=True)
    return path


class Yolo11Detector:
    def __init__(self, model_path: Path, labels: dict[int, str], confidence: float):
        import onnxruntime as ort

        self.session = ort.InferenceSession(
            str(model_path), sess_options=_ocr_session_options(), providers=["CPUExecutionProvider"]
        )
        input_info = self.session.get_inputs()[0]
        self.input_name = input_info.name
        height, width = input_info.shape[-2:]
        self.height = height if isinstance(height, int) else 640
        self.width = width if isinstance(width, int) else 640
        self.labels = labels
        self.confidence = confidence

    def predict(self, image: np.ndarray) -> list[DetectionResult]:
        height, width = image.shape[:2]
        scale = min(self.width / width, self.height / height)
        resized_w, resized_h = max(1, round(width * scale)), max(1, round(height * scale))
        left, top = (self.width - resized_w) // 2, (self.height - resized_h) // 2
        padded = np.full((self.height, self.width, 3), 114, np.uint8)
        padded[top:top + resized_h, left:left + resized_w] = cv2.resize(image, (resized_w, resized_h))
        blob = cv2.dnn.blobFromImage(padded, scalefactor=1 / 255, swapRB=True)
        predictions = self.session.run(None, {self.input_name: blob})[0][0].T
        class_probs = predictions[:, 4:]
        class_ids = class_probs.argmax(axis=1)
        scores = class_probs.max(axis=1)
        detections = []
        for class_id, label in self.labels.items():
            selected = (class_ids == class_id) & (scores > self.confidence)
            if not selected.any():
                continue
            boxes = predictions[selected, :4].copy()
            selected_scores = scores[selected]
            boxes[:, :2] -= boxes[:, 2:] / 2
            for index in cv2.dnn.NMSBoxes(boxes.tolist(), selected_scores.tolist(), self.confidence, 0.45):
                x, y, box_w, box_h = boxes[index]
                x1 = max(0, round((x - left) * width / resized_w))
                y1 = max(0, round((y - top) * height / resized_h))
                x2 = min(width, round((x + box_w - left) * width / resized_w))
                y2 = min(height, round((y + box_h - top) * height / resized_h))
                if x1 < x2 and y1 < y2:
                    detections.append(DetectionResult.from_detection_data(
                        (x1, y1, x2, y2), float(selected_scores[index]), label
                    ))
        return sorted(detections, key=lambda det: det.confidence, reverse=True)


def get_plate_detector():
    global _detector
    if _detector is None:
        _detector = Yolo11Detector(
            _load_model_file(PLATE_MODEL_URL, PLATE_MODEL_HASH), {0: "license_plate"}, _DETECTOR_CONF_THRESH
        )
    return _detector


@lru_cache(maxsize=1)
def get_vehicle_detector():
    try:
        return Yolo11Detector(
            _load_model_file(VEHICLE_MODEL_URL, VEHICLE_MODEL_HASH),
            {2: "car", 3: "motorcycle", 5: "bus", 7: "truck"},
            0.30,
        )
    except Exception as exc:
        print(f"[VEHICLE] Không nạp được mô hình phân loại xe: {exc}", file=sys.stderr)
        return None


def match_vehicle(bounds: tuple[int, int, int, int], vehicles):
    x1, y1, x2, y2 = bounds
    plate_area = (x2 - x1) * (y2 - y1)
    if plate_area <= 0:
        return None

    best_vehicle, best_score = None, 0.0
    for vehicle in vehicles:
        if vehicle.label not in VEHICLE_TYPES:
            continue
        box = vehicle.bounding_box
        overlap_w = max(0, min(x2, box.x2) - max(x1, box.x1))
        overlap_h = max(0, min(y2, box.y2) - max(y1, box.y1))
        coverage = overlap_w * overlap_h / plate_area
        score = coverage * vehicle.confidence
        if coverage >= 0.5 and score > best_score:
            best_vehicle, best_score = vehicle, score
    return best_vehicle


def crop_vehicle(frame: np.ndarray, vehicle) -> np.ndarray | None:
    if vehicle is None:
        return None
    height, width = frame.shape[:2]
    box = vehicle.bounding_box
    left, top = max(0, int(box.x1)), max(0, int(box.y1))
    right, bottom = min(width, int(box.x2)), min(height, int(box.y2))
    if left >= right or top >= bottom:
        return None
    crop = frame[top:bottom, left:right]
    return crop if crop.size else None


def get_plate_ocr():
    global _plate_ocr
    if _plate_ocr is None and LicensePlateRecognizer is not None:
        _plate_ocr = LicensePlateRecognizer(
            hub_ocr_model=OCR_MODEL_NAME,
            device="cpu",
            providers=["CPUExecutionProvider"],
            sess_options=_ocr_session_options(),
        )
    return _plate_ocr


# ===========================================================================
# 2. Chuẩn hóa biển số Việt Nam & xử lý ảnh / kéo phẳng (rectify)
# ===========================================================================

def clean_text(text: str) -> str:
    return re.sub(r"[^A-Z0-9]", "", text.upper())


def detect_plate_layout(bounds: tuple[int, int, int, int]) -> str:
    x1, y1, x2, y2 = bounds
    w = max(1, x2 - x1)
    h = max(1, y2 - y1)
    return "single_row" if (w / h) >= _SINGLE_ROW_ASPECT_MIN else "two_row"


def plate_real_size_cm(layout: str) -> tuple[float, float]:
    return (_PLATE_SINGLE_W_CM, _PLATE_SINGLE_H_CM) if layout == "single_row" else (_PLATE_TWO_W_CM, _PLATE_TWO_H_CM)


def plate_from_parts(prefix: str, suffix: str) -> tuple[str, int] | None:
    if not re.fullmatch(r"[A-Z0-9]{2}[A-Z][A-Z0-9]?", prefix) or len(suffix) not in (4, 5):
        return None
    region = prefix[:2].translate(_DIGIT_FIXES)
    digits = suffix.translate(_DIGIT_FIXES)
    if not re.fullmatch(r"[1-9]\d", region) or not digits.isdigit():
        return None
    normalized = region + prefix[2:] + digits
    replacements = sum(a != b for a, b in zip(prefix + suffix, normalized))
    return (normalized, replacements) if replacements <= 2 else None


def normalize_vietnamese_plate(text: str, layout: str = "auto") -> tuple[str, int] | None:
    cleaned = clean_text(text)
    if len(cleaned) < 7:
        return None

    candidates: list[tuple[str, int]] = []
    for size in (3, 4):
        parsed = plate_from_parts(cleaned[:size], cleaned[size:])
        if parsed is not None:
            candidates.append(parsed)

    if layout in ("two_row", "auto"):
        for size in (3, 4):
            if len(cleaned) <= size:
                continue
            swapped = cleaned[size:] + cleaned[:size]
            parsed = plate_from_parts(swapped[:size], swapped[size:])
            if parsed is not None:
                candidates.append(parsed)

    return min(candidates, key=lambda r: r[1]) if candidates else None


def _order_quad_points(pts: np.ndarray) -> np.ndarray:
    pts = np.asarray(pts, dtype=np.float32).reshape(4, 2)
    s = pts.sum(axis=1)
    d = np.diff(pts, axis=1).reshape(-1)
    tl, br = pts[np.argmin(s)], pts[np.argmax(s)]
    tr, bl = pts[np.argmin(d)], pts[np.argmax(d)]
    w_top = float(np.linalg.norm(tr - tl))
    w_bot = float(np.linalg.norm(br - bl))
    if w_top < 0.3 * max(w_bot, 1.0) or w_bot < 0.3 * max(w_top, 1.0):
        tr, bl = bl, tr
    return np.array([tl, tr, br, bl], dtype=np.float32)


def _quad_angles_valid(quad: np.ndarray, min_deg: float = 68.0, max_deg: float = 112.0) -> bool:
    pts = _order_quad_points(quad)
    for i in range(4):
        v1 = pts[(i - 1) % 4] - pts[i]
        v2 = pts[(i + 1) % 4] - pts[i]
        n1, n2 = float(np.linalg.norm(v1)), float(np.linalg.norm(v2))
        if n1 < 8.0 or n2 < 8.0:
            return False
        cos_val = float(np.clip(np.dot(v1, v2) / (n1 * n2), -1.0, 1.0))
        if not (min_deg <= float(np.degrees(np.arccos(cos_val))) <= max_deg):
            return False
    return True


def _warp_quad(image: np.ndarray, quad: np.ndarray, pad_out: float = 0.02) -> np.ndarray | None:
    if not _quad_angles_valid(quad):
        return None
    tl, tr, br, bl = _order_quad_points(quad)
    width = int(round(max(np.linalg.norm(tr - tl), np.linalg.norm(br - bl))))
    height = int(round(max(np.linalg.norm(bl - tl), np.linalg.norm(br - tr))))
    if width < 24 or height < 12 or not (0.6 <= width / float(height) <= 6.2):
        return None
    if pad_out > 0:
        center = (tl + tr + br + bl) / 4.0
        scale = 1.0 + pad_out
        tl = center + (tl - center) * scale
        tr = center + (tr - center) * scale
        br = center + (br - center) * scale
        bl = center + (bl - center) * scale
    dst = np.array([[0, 0], [width - 1, 0], [width - 1, height - 1], [0, height - 1]], dtype=np.float32)
    matrix = cv2.getPerspectiveTransform(np.array([tl, tr, br, bl], dtype=np.float32), dst)
    return cv2.warpPerspective(
        image, matrix, (width, height), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE
    )


def _quad_from_contour(cnt: np.ndarray, img_w: int, img_h: int) -> tuple[np.ndarray | None, float]:
    img_area = float(img_w * img_h)
    hull = cv2.convexHull(cnt)
    area = cv2.contourArea(hull)
    if area < 0.12 * img_area or area > 0.90 * img_area:
        return None, 0.0
    bx, by, bw, bh = cv2.boundingRect(hull)
    if (int(bx <= 1) + int(by <= 1) + int(bx + bw >= img_w - 1) + int(by + bh >= img_h - 1)) >= 3:
        return None, 0.0
    _, (rw, rh), _ = cv2.minAreaRect(hull)
    if rw * rh <= 0 or (area / (rw * rh)) < 0.80:
        return None, 0.0
    peri = cv2.arcLength(hull, True)
    for eps in (0.02, 0.03, 0.04, 0.05):
        approx = cv2.approxPolyDP(hull, eps * peri, True)
        if len(approx) == 4 and cv2.isContourConvex(approx):
            quad = approx.reshape(4, 2).astype(np.float32)
            if _quad_angles_valid(quad):
                tl, tr, br, bl = _order_quad_points(quad)
                w = max(np.linalg.norm(tr - tl), np.linalg.norm(br - bl))
                h = max(np.linalg.norm(bl - tl), np.linalg.norm(br - tr))
                if h > 0 and 0.6 <= (w / h) <= 6.2:
                    return quad, area
    return None, 0.0


def _find_plate_quad(gray: np.ndarray) -> np.ndarray | None:
    img_h, img_w = gray.shape[:2]
    if img_h < 16 or img_w < 24:
        return None
    blurred = cv2.GaussianBlur(gray, (5, 5), 0)
    clahe = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8)).apply(blurred)
    _, otsu = cv2.threshold(clahe, 0, 255, cv2.THRESH_BINARY | cv2.THRESH_OTSU)
    k_close = cv2.getStructuringElement(cv2.MORPH_RECT, (5, 5))
    k_open = cv2.getStructuringElement(cv2.MORPH_RECT, (3, 3))
    bright_mask = cv2.morphologyEx(otsu, cv2.MORPH_CLOSE, k_close, iterations=2)
    bright_mask = cv2.morphologyEx(bright_mask, cv2.MORPH_OPEN, k_open, iterations=1)
    edge_mask = cv2.morphologyEx(cv2.Canny(blurred, 60, 160), cv2.MORPH_CLOSE, k_open, iterations=1)

    best_quad, best_score = None, 0.0
    for mask, mode in ((bright_mask, cv2.RETR_EXTERNAL), (edge_mask, cv2.RETR_LIST)):
        contours, _ = cv2.findContours(mask, mode, cv2.CHAIN_APPROX_SIMPLE)
        for cnt in sorted(contours, key=cv2.contourArea, reverse=True)[:15]:
            quad, score = _quad_from_contour(cnt, img_w, img_h)
            if quad is not None and score > best_score:
                best_quad, best_score = quad, score
        if best_quad is not None:
            break
    return best_quad


def _normalize_min_area_angle(rect) -> float:
    _, (w, h), angle = rect
    if w < h:
        angle -= 90.0
    while angle <= -45.0:
        angle += 90.0
    while angle > 45.0:
        angle -= 90.0
    return float(angle)


def _rotate_bound(image: np.ndarray, angle: float) -> np.ndarray:
    h, w = image.shape[:2]
    cx, cy = w / 2.0, h / 2.0
    matrix = cv2.getRotationMatrix2D((cx, cy), angle, 1.0)
    cos_a, sin_a = abs(matrix[0, 0]), abs(matrix[0, 1])
    new_w, new_h = int(round(h * sin_a + w * cos_a)), int(round(h * cos_a + w * sin_a))
    matrix[0, 2] += (new_w / 2.0) - cx
    matrix[1, 2] += (new_h / 2.0) - cy
    return cv2.warpAffine(image, matrix, (new_w, new_h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE)


def _estimate_angle_from_bars(gray_region: np.ndarray) -> float | None:
    if gray_region.size == 0 or gray_region.shape[0] < 12 or gray_region.shape[1] < 20:
        return None
    _, inv = cv2.threshold(gray_region, 0, 255, cv2.THRESH_BINARY_INV | cv2.THRESH_OTSU)
    kx = max(5, int(round(gray_region.shape[1] * 0.12)))
    bars = cv2.dilate(inv, cv2.getStructuringElement(cv2.MORPH_RECT, (kx, 3)), iterations=1)
    contours, _ = cv2.findContours(bars, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    core_area = float(gray_region.shape[0] * gray_region.shape[1])
    angles, weights = [], []
    for cnt in contours:
        area = cv2.contourArea(cnt)
        if area < 0.06 * core_area:
            continue
        rect = cv2.minAreaRect(cnt)
        _, (rw, rh), _ = rect
        if max(rw, rh) / max(1.0, min(rw, rh)) >= 1.4:
            a = _normalize_min_area_angle(rect)
            if abs(a) <= 35.0:
                angles.append(a)
                weights.append(area)
    return float(np.average(angles, weights=weights)) if angles else None


def rectify_plate_crop(image: np.ndarray, layout: str = "auto") -> tuple[np.ndarray, bool]:
    if image.size == 0:
        return image, False
    gray = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY) if image.ndim == 3 else image
    quad = _find_plate_quad(gray)
    if quad is not None:
        warped = _warp_quad(image, quad)
        if warped is not None:
            return warped, True

    h, w = gray.shape[:2]
    angle = None
    if layout == "two_row":
        angles = [a for a in (_estimate_angle_from_bars(gray[: h // 2, :]), _estimate_angle_from_bars(gray[h // 2 :, :])) if a is not None]
        if angles:
            angle = float(np.mean(angles))
    else:
        angle = _estimate_angle_from_bars(gray[int(h * 0.14) : int(h * 0.86), int(w * 0.10) : int(w * 0.90)])
    if angle is not None and 2.0 <= abs(angle) <= 35.0:
        return _rotate_bound(image, angle), True
    return image, False


def _crop_with_cm_padding(image: np.ndarray, bounds: tuple[int, int, int, int], pad_cm: float = 1.5, layout: str = "auto") -> np.ndarray:
    img_h, img_w = image.shape[:2]
    x1, y1, x2, y2 = bounds
    bw, bh = max(1, x2 - x1), max(1, y2 - y1)
    if layout == "auto":
        layout = detect_plate_layout(bounds)
    plate_w_cm, plate_h_cm = plate_real_size_cm(layout)
    pad_x = int(round(pad_cm * (bw / plate_w_cm)))
    pad_y = int(round(pad_cm * (bh / plate_h_cm)))
    return image[max(0, y1 - pad_y) : min(img_h, y2 + pad_y), max(0, x1 - pad_x) : min(img_w, x2 + pad_x)]


def _crop_tight(image: np.ndarray, bounds: tuple[int, int, int, int]) -> np.ndarray:
    img_h, img_w = image.shape[:2]
    x1, y1, x2, y2 = bounds
    return image[max(0, y1) : min(img_h, y2), max(0, x1) : min(img_w, x2)]


def split_two_row_plate(crop: np.ndarray) -> tuple[np.ndarray, np.ndarray] | None:
    if crop.size == 0 or crop.shape[0] < 20:
        return None
    gray = cv2.cvtColor(crop, cv2.COLOR_BGR2GRAY) if crop.ndim == 3 else crop
    _, inv = cv2.threshold(gray, 0, 255, cv2.THRESH_BINARY_INV | cv2.THRESH_OTSU)
    row_sum = inv.sum(axis=1).astype(np.float64)
    if row_sum.max() <= 0:
        return None
    in_text = row_sum > (row_sum.max() * 0.10)
    gaps: list[tuple[int, int]] = []
    start = None
    for i, v in enumerate(in_text):
        if not v and start is None:
            start = i
        elif v and start is not None:
            gaps.append((start, i))
            start = None
    if start is not None:
        gaps.append((start, len(in_text)))
    if not gaps:
        return None
    mid = len(in_text) // 2
    best_gap = min(gaps, key=lambda g: abs((g[0] + g[1]) // 2 - mid))
    if (best_gap[1] - best_gap[0]) < max(3, int(0.03 * crop.shape[0])):
        return None
    split_y = (best_gap[0] + best_gap[1]) // 2
    top, bot = crop[:split_y], crop[split_y:]
    return (top, bot) if (top.size > 0 and bot.size > 0) else None


# ===========================================================================
# 3. Nhận diện NHIỀU biển số tốc độ cao trong vùng tìm kiếm tối ưu (ROI)
# ===========================================================================

def _ocr_single_crop(ocr, crop: np.ndarray) -> tuple[str, float] | None:
    if crop.size == 0:
        return None
    preds = ocr.run(crop, return_confidence=True)
    if not preds:
        return None
    pred = preds[0]
    raw_text = (pred.plate or "").strip()
    if not raw_text:
        return None
    char_probs = getattr(pred, "char_probs", None)
    if char_probs is not None and len(char_probs) > 0:
        active_len = max(1, min(len(raw_text), len(char_probs)))
        conf = float(np.mean(char_probs[:active_len]))
    else:
        conf = 0.75
    return raw_text, conf


def _ocr_crop_with_raw_fallback(
    ocr,
    crop: np.ndarray,
    bounds: tuple[int, int, int, int],
    det_conf: float,
    layout: str,
) -> tuple[str | None, float, bool]:
    if crop.size == 0:
        return None, 0.0, False

    raw_fallback: tuple[str, float] | None = None
    valid_split: tuple[str, float, bool] | None = None

    if layout == "two_row":
        parts = split_two_row_plate(crop)
        if parts is not None:
            top_res = _ocr_single_crop(ocr, parts[0])
            bot_res = _ocr_single_crop(ocr, parts[1])
            if top_res and bot_res:
                combined_raw = top_res[0] + bot_res[0]
                ocr_conf = (top_res[1] + bot_res[1]) / 2.0
                parsed = normalize_vietnamese_plate(combined_raw, layout="two_row")
                if parsed:
                    text, edits = parsed
                    conf = max(0.0, min(1.0, ocr_conf * (0.85 + 0.15 * min(1.0, det_conf)) - 0.08 * edits))
                    valid_split = (text, conf, True)
                else:
                    cleaned = clean_text(combined_raw)
                    if len(cleaned) >= 4:
                        raw_fallback = (cleaned, ocr_conf * 0.8)

    res = _ocr_single_crop(ocr, crop)
    if res is not None:
        raw_text, ocr_conf = res
        parsed = normalize_vietnamese_plate(raw_text, layout=layout)
        if parsed:
            text, edits = parsed
            conf = max(0.0, min(1.0, ocr_conf * (0.85 + 0.15 * min(1.0, det_conf)) - 0.08 * edits))
            return valid_split if valid_split is not None and valid_split[1] >= conf else (text, conf, True)
        cleaned = clean_text(raw_text)
        if len(cleaned) >= 4 and (raw_fallback is None or ocr_conf > raw_fallback[1]):
            raw_fallback = (cleaned, ocr_conf * 0.8)

    if valid_split is not None:
        return valid_split
    if raw_fallback is not None:
        return raw_fallback[0], raw_fallback[1], False
    return None, 0.0, False


def recognize_plates_in_frame(
    frame: np.ndarray,
    roi_norm: tuple[float, float, float, float] | None = None,
    max_plates: int = 10,
    show_raw: bool = True,
) -> FrameDetectionResult:
    """Nhận diện biển số bằng YOLO11n và FastPlateOCR trong vùng quét đã chọn."""
    started = time.monotonic()
    h, w = frame.shape[:2]

    if roi_norm is not None:
        rx1 = max(0, min(w - 1, int(round(roi_norm[0] * w))))
        ry1 = max(0, min(h - 1, int(round(roi_norm[1] * h))))
        rx2 = max(rx1 + 1, min(w, int(round(roi_norm[2] * w))))
        ry2 = max(ry1 + 1, min(h, int(round(roi_norm[3] * h))))
        target = frame[ry1:ry2, rx1:rx2]
    else:
        rx1, ry1 = 0, 0
        target = frame

    if target.size == 0:
        return FrameDetectionResult(plates=[], processing_time_ms=0, timestamp=time.time())

    detector = get_plate_detector()
    ocr = get_plate_ocr()
    if detector is None or ocr is None:
        return FrameDetectionResult(
            plates=[],
            processing_time_ms=round((time.monotonic() - started) * 1000),
            timestamp=time.time(),
        )

    th, tw = target.shape[:2]
    detections = detector.predict(target)
    if not detections:
        return FrameDetectionResult(
            plates=[],
            processing_time_ms=round((time.monotonic() - started) * 1000),
            timestamp=time.time(),
        )

    def _foreground_score(det) -> float:
        bb = det.bounding_box
        area = max(1, (min(tw, int(bb.x2)) - max(0, int(bb.x1))) * (min(th, int(bb.y2)) - max(0, int(bb.y1))))
        return area * (0.5 + 0.5 * float(det.confidence))

    detections = sorted(detections, key=_foreground_score, reverse=True)
    results: list[DetectedPlateInfo] = []
    seen_valid: dict[str, int] = {}

    for det in detections[:max_plates]:
        bb = det.bounding_box
        bounds_local = (
            max(0, int(bb.x1)),
            max(0, int(bb.y1)),
            min(tw, int(bb.x2)),
            min(th, int(bb.y2)),
        )
        if bounds_local[2] <= bounds_local[0] or bounds_local[3] <= bounds_local[1]:
            continue

        det_conf = float(det.confidence)
        layout = detect_plate_layout(bounds_local)
        tight_crop = _crop_tight(target, bounds_local)

        best_text, best_conf, best_valid = _ocr_crop_with_raw_fallback(ocr, tight_crop, bounds_local, det_conf, layout)
        best_crop = tight_crop

        if not best_valid or best_conf < 0.85:
            padded_crop = _crop_with_cm_padding(target, bounds_local, pad_cm=1.5, layout=layout)
            rectified_crop, changed = rectify_plate_crop(padded_crop, layout=layout)
            if changed:
                r_text, r_conf, r_valid = _ocr_crop_with_raw_fallback(ocr, rectified_crop, bounds_local, det_conf, layout)
                if r_text and ((r_valid and not best_valid) or (r_valid == best_valid and r_conf > best_conf)):
                    best_text, best_conf, best_valid = r_text, r_conf, r_valid
                    best_crop = rectified_crop

        if not best_text:
            if not show_raw:
                continue
            best_text = "..."
            best_conf = round(det_conf, 3)
            best_valid = False
        elif not best_valid and not show_raw:
            continue

        bounds_global = (
            bounds_local[0] + rx1,
            bounds_local[1] + ry1,
            bounds_local[2] + rx1,
            bounds_local[3] + ry1,
        )
        item = DetectedPlateInfo(
            plate_text=best_text,
            confidence=round(best_conf, 3),
            bounds=bounds_global,
            is_valid_vn=best_valid,
            crop_image=best_crop,
        )

        if best_valid:
            if best_text in seen_valid:
                old_idx = seen_valid[best_text]
                if item.confidence > results[old_idx].confidence:
                    results[old_idx] = item
            else:
                seen_valid[best_text] = len(results)
                results.append(item)
        else:
            results.append(item)

    results.sort(key=lambda p: (p.is_valid_vn, p.confidence), reverse=True)
    return FrameDetectionResult(
        plates=results,
        processing_time_ms=round((time.monotonic() - started) * 1000),
        timestamp=time.time(),
    )


def save_plate_crop(
    crop: np.ndarray,
    plate_text: str,
    crop_dir: Path,
    fx: float = 1.2,
    fy: float = 1.2,
    jpeg_quality: int = 90,
) -> str | None:
    if crop is None or crop.size == 0:
        return None
    out = crop
    if fx != 1.0 or fy != 1.0:
        h, w = out.shape[:2]
        new_w, new_h = max(1, int(round(w * fx))), max(1, int(round(h * fy)))
        interp = cv2.INTER_CUBIC if (fx >= 1.0 and fy >= 1.0) else (cv2.INTER_AREA if (fx < 1.0 and fy < 1.0) else cv2.INTER_LINEAR)
        out = cv2.resize(out, (new_w, new_h), interpolation=interp)

    crop_dir.mkdir(parents=True, exist_ok=True)
    safe_name = re.sub(r"[^A-Z0-9]", "", plate_text.upper()) or "PLATE"
    target = crop_dir / f"{safe_name}_{time.strftime('%H%M%S')}_{uuid.uuid4().hex[:6]}.jpg"
    ok = cv2.imwrite(str(target), out, [cv2.IMWRITE_JPEG_QUALITY, jpeg_quality])
    return str(target) if ok else None


# ===========================================================================
# 4. Lấy URL stream trực tiếp từ YouTube bằng yt-dlp (KHÔNG tải file)
# ===========================================================================

def resolve_youtube_stream(youtube_url: str, max_height: int = 1080) -> dict[str, Any]:
    try:
        import yt_dlp
    except ImportError as exc:
        raise RuntimeError("Thiếu thư viện yt-dlp. Cài đặt bằng lệnh: pip install -U yt-dlp") from exc

    fmt = (
        f"best[height<={max_height}][ext=mp4][protocol^=http]/"
        f"bestvideo[height<={max_height}][ext=mp4][protocol^=http]/"
        f"best[height<={max_height}]/"
        f"bestvideo[height<={max_height}]/"
        "best"
    )
    ydl_opts = {
        "format": fmt,
        "quiet": True,
        "no_warnings": True,
        "noplaylist": True,
        "skip_download": True,
    }
    with yt_dlp.YoutubeDL(ydl_opts) as ydl:
        info = ydl.extract_info(youtube_url, download=False)

    if not info:
        raise RuntimeError("Không lấy được thông tin luồng từ YouTube.")

    stream_url = info.get("url")
    if not stream_url and info.get("requested_formats"):
        stream_url = info["requested_formats"][0].get("url")
    if not stream_url:
        raise RuntimeError("Không tìm thấy stream URL hợp lệ từ video YouTube này.")

    return {
        "stream_url": stream_url,
        "title": info.get("title") or "YouTube Stream",
        "is_live": bool(info.get("is_live")),
        "fps": float(info.get("fps") or 25.0),
        "width": info.get("width"),
        "height": info.get("height"),
    }


def open_stream_capture(stream_url: str) -> cv2.VideoCapture:
    os.environ.setdefault(
        "OPENCV_FFMPEG_CAPTURE_OPTIONS",
        "reconnect;1|reconnect_streamed;1|reconnect_delay_max;5",
    )
    cap = cv2.VideoCapture(stream_url, cv2.CAP_FFMPEG)
    if not cap.isOpened():
        cap = cv2.VideoCapture(stream_url)
    if cap.isOpened():
        cap.set(cv2.CAP_PROP_BUFFERSIZE, 1)
    return cap


# ===========================================================================
# 5. Bộ lọc chống spam terminal cho NHIỀU biển số đồng thời
# ===========================================================================

class MultiPlateEventFilter:
    def __init__(
        self,
        confirm_frames: int = 1,
        cooldown_sec: float = 5.0,
        min_conf: float = DEFAULT_MIN_CONFIDENCE,
        window_sec: float = 3.0,
    ):
        self.confirm_frames = max(1, confirm_frames)
        self.cooldown_sec = max(0.0, cooldown_sec)
        self.min_conf = min_conf
        self.window_sec = max(1.0, window_sec)
        self._sightings: dict[str, deque[float]] = {}
        self._last_emitted: dict[str, float] = {}

    def rearm(self, plates: frozenset[str]) -> None:
        for plate in plates:
            self._sightings.pop(plate, None)
            self._last_emitted.pop(plate, None)

    def update(self, plates: list[DetectedPlateInfo], *, now: float | None = None) -> list[DetectedPlateInfo]:
        now = time.monotonic() if now is None else now
        confirmed: list[DetectedPlateInfo] = []

        for item in plates:
            if not (item.is_valid_vn and item.confidence > self.min_conf):
                continue

            q = self._sightings.setdefault(item.plate_text, deque())
            q.append(now)
            while q and (now - q[0]) > self.window_sec:
                q.popleft()

            if len(q) < self.confirm_frames:
                continue

            last_time = self._last_emitted.get(item.plate_text)
            if last_time is not None and (now - last_time) < self.cooldown_sec:
                continue

            self._last_emitted[item.plate_text] = now
            q.clear()
            confirmed.append(item)

        stale = [k for k, q in self._sightings.items() if not q or (now - q[-1]) > self.window_sec * 2]
        for k in stale:
            del self._sightings[k]

        return confirmed


# ===========================================================================
# 6. Vẽ giao diện thời gian thực (làm tối nhẹ vùng ngoài ROI để thấy rõ vùng quét)
# ===========================================================================

@lru_cache(maxsize=1)
def _crop_label_font():
    windows_font = Path(os.environ.get("WINDIR", "C:/Windows")) / "Fonts" / "segoeui.ttf"
    try:
        return ImageFont.truetype(str(windows_font) if windows_font.is_file() else "DejaVuSans.ttf", 16)
    except OSError:
        return ImageFont.load_default()


@lru_cache(maxsize=32)
def _crop_label_mask(label: str) -> np.ndarray:
    font = _crop_label_font()
    x1, y1, x2, y2 = font.getbbox(label)
    mask = Image.new("L", (x2 - x1, y2 - y1))
    ImageDraw.Draw(mask).text((-x1, -y1), label, font=font, fill=255)
    return np.asarray(mask)


def _draw_crop_thumbnail(canvas, crop, left, top, width, height, color):
    crop_h, crop_w = crop.shape[:2]
    scale = min(width / crop_w, height / crop_h)
    thumb_w = max(1, round(crop_w * scale))
    thumb_h = max(1, round(crop_h * scale))
    interpolation = cv2.INTER_AREA if scale < 1 else cv2.INTER_LINEAR
    left += (width - thumb_w) // 2
    top += (height - thumb_h) // 2
    canvas[top:top + thumb_h, left:left + thumb_w] = cv2.resize(
        crop, (thumb_w, thumb_h), interpolation=interpolation
    )
    cv2.rectangle(canvas, (left - 1, top - 1), (left + thumb_w, top + thumb_h), color, 1)


def draw_camera_overlay(
    frame: np.ndarray,
    result: FrameDetectionResult,
    recent_crops: deque[tuple[str, np.ndarray, str | None, np.ndarray | None]],
    roi_norm: tuple[float, float, float, float] | None,
    roi_label: str,
    camera_label: str,
    stream_fps: float,
    paused: bool,
    hold_sec: float = 0.8,
) -> np.ndarray:
    h, w = frame.shape[:2]

    # 1. Làm tối nhẹ vùng ngoài ROI và kẻ viền vùng tìm kiếm
    if roi_norm is not None:
        rx1, ry1 = round(roi_norm[0] * w), round(roi_norm[1] * h)
        rx2, ry2 = round(roi_norm[2] * w), round(roi_norm[3] * h)
        canvas = cv2.convertScaleAbs(frame, alpha=0.55)
        canvas[ry1:ry2, rx1:rx2] = frame[ry1:ry2, rx1:rx2]
        cv2.rectangle(canvas, (rx1, ry1), (rx2 - 1, ry2 - 1), (0, 220, 255), 2)
        cv2.putText(
            canvas,
            f"SEARCH ZONE: {roi_label}  [1-4 / r]",
            (rx1 + 8, max(54, ry1 - 8)),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.55,
            (0, 220, 255),
            2,
            cv2.LINE_AA,
        )
    else:
        canvas = frame.copy()

    # 2. Vẽ toàn bộ biển số đang thấy theo thời gian thực
    is_live_fresh = (time.time() - result.timestamp) <= hold_sec
    active_plates = result.plates if is_live_fresh else []
    valid_live = [p for p in active_plates if p.is_valid_vn]

    for item in active_plates:
        x1, y1, x2, y2 = item.bounds
        color = (0, 235, 80) if item.is_valid_vn else (0, 190, 255)
        cv2.rectangle(canvas, (x1, y1), (x2, y2), color, 3)

        label = f"{item.plate_text} ({item.confidence:.2f})"
        (tw, th), _ = cv2.getTextSize(label, cv2.FONT_HERSHEY_SIMPLEX, 0.72, 2)
        ly = max(th + 10, y1 - 8)
        cv2.rectangle(canvas, (x1, ly - th - 8), (x1 + tw + 12, ly + 4), color, -1)
        cv2.putText(
            canvas,
            label,
            (x1 + 6, ly - 2),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.72,
            (15, 15, 15),
            2,
            cv2.LINE_AA,
        )

    # 3. Thanh trạng thái trên cùng
    header_strip = canvas[:39]
    cv2.convertScaleAbs(header_strip, dst=header_strip, alpha=0.28, beta=20 * 0.72)

    now_str = time.strftime("%Y-%m-%d %H:%M:%S")
    status_tag = "PAUSED" if paused else "REALTIME"
    status_color = (0, 180, 255) if paused else (0, 255, 100)
    cv2.circle(canvas, (18, 19), 6, status_color, -1)
    header = (
        f"{status_tag} | {camera_label} | {now_str} | "
        f"{stream_fps:.1f} FPS | Live: {len(valid_live)}/{len(active_plates)} | OCR: {result.processing_time_ms}ms"
    )
    cv2.putText(
        canvas,
        header,
        (32, 25),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.54,
        (240, 240, 240),
        1,
        cv2.LINE_AA,
    )

    # 4. Bảng LIVE NOW góc trên trái
    live_box_w = 240
    live_rows = active_plates[:6]
    live_box_h = 30 + max(1, len(live_rows)) * 24
    panel_l = canvas[48:49 + live_box_h, 12:13 + live_box_w]
    if panel_l.size:
        cv2.convertScaleAbs(panel_l, dst=panel_l, alpha=0.32, beta=15 * 0.68)
    cv2.putText(
        canvas,
        f"LIVE NOW ({len(active_plates)})",
        (22, 68),
        cv2.FONT_HERSHEY_SIMPLEX,
        0.54,
        (0, 255, 110),
        1,
        cv2.LINE_AA,
    )
    if not live_rows:
        cv2.putText(
            canvas,
            "Dang quet...",
            (22, 92),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.50,
            (175, 175, 175),
            1,
            cv2.LINE_AA,
        )
    else:
        for idx, item in enumerate(live_rows):
            row_y = 92 + idx * 24
            txt_color = (120, 255, 140) if item.is_valid_vn else (80, 210, 255)
            cv2.putText(
                canvas,
                f"{item.plate_text:<10} {item.confidence:.2f}",
                (22, row_y),
                cv2.FONT_HERSHEY_SIMPLEX,
                0.54,
                txt_color,
                1,
                cv2.LINE_AA,
            )

    # 5. Hàng đợi ảnh biển số ở 1/5 bên phải
    x0 = 4 * w // 5
    if recent_crops and w - x0 >= 48 and h >= 120:
        y0 = 48
        row_h = max(44, min(100, (h - y0 - 29) // RECENT_PLATE_LIMIT))
        visible_crops = list(recent_crops)[: (h - y0 - 29) // row_h]
        panel_end = y0 + 29 + len(visible_crops) * row_h
        panel_r = canvas[y0:panel_end, x0:w]
        cv2.convertScaleAbs(panel_r, dst=panel_r, alpha=0.32, beta=15 * 0.68)
        cv2.putText(
            canvas,
            "RECENT PLATES",
            (x0 + 10, y0 + 20),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.52,
            (0, 235, 80),
            1,
            cv2.LINE_AA,
        )
        for idx, (plate_text, plate_crop, vehicle_type, vehicle_crop) in enumerate(visible_crops):
            top = y0 + 29 + idx * row_h
            green = (0, 235, 80)
            left = x0 + 6
            image_y = top + 21
            image_h = row_h - 25
            image_w = w - x0 - 12
            if vehicle_crop is not None:
                vehicle_w = image_w * 3 // 5
                _draw_crop_thumbnail(canvas, vehicle_crop, left, image_y, vehicle_w, image_h, green)
                left += vehicle_w + 4
                image_w -= vehicle_w + 4
            _draw_crop_thumbnail(canvas, plate_crop, left, image_y, image_w, image_h, green)
            mask = _crop_label_mask(f"{plate_text} - {vehicle_type or 'chưa rõ'}")
            text_h, text_w = mask.shape
            if text_w > w - x0 - 12:
                fitted_w = w - x0 - 12
                mask = cv2.resize(mask, (fitted_w, max(1, round(text_h * fitted_w / text_w))), interpolation=cv2.INTER_AREA)
                text_h, text_w = mask.shape
            text_x = x0 + 6
            text_y = top + 2
            canvas[text_y:text_y + text_h, text_x:text_x + text_w][mask > 80] = green

    return canvas


# ===========================================================================
# 7. Luồng OCR liên tục + vòng lặp hiển thị thời gian thực
# ===========================================================================

def parse_roi(raw: str | None) -> tuple[float, float, float, float] | None:
    if not raw or raw.strip().lower() in ("full", "none", "off"):
        return None
    parts = [float(p.strip()) for p in raw.split(",")]
    if len(parts) != 4 or not all(0.0 <= v <= 1.0 for v in parts) or parts[0] >= parts[2] or parts[1] >= parts[3]:
        raise ValueError("ROI phải có dạng x1,y1,x2,y2 trong khoảng [0.0, 1.0], ví dụ: 0.05,0.42,0.95,0.92")
    return (parts[0], parts[1], parts[2], parts[3])


def run_youtube_camera_simulator(args: argparse.Namespace) -> None:
    url = (args.url or YOUTUBE_URL).strip()
    if not url:
        url = input("Nhập link video hoặc livestream YouTube: ").strip()
    if not url:
        raise SystemExit("Chưa có link YouTube để chạy.")

    initial_roi = parse_roi(args.roi)
    roi_state: dict[str, Any] = {
        "norm": initial_roi,
        "label": ROI_PRESETS["4"][0] if initial_roi is None else args.roi,
    }
    crop_dir = Path(args.crop_dir).resolve()

    print("[INIT] Đang nạp model YOLO11n + FastPlateOCR...")
    if get_plate_detector() is None or get_plate_ocr() is None:
        raise SystemExit(
            "Thiếu open-image-models hoặc fast-plate-ocr. "
            "Cài bằng lệnh: pip install -U open-image-models fast-plate-ocr"
        )

    print(f"[STREAM] Đang mở luồng trực tiếp từ YouTube (không tải về): {url}")
    stream_info = resolve_youtube_stream(url, max_height=args.max_height)
    print(
        f"[STREAM] Tiêu đề: {stream_info['title']} | "
        f"Live: {stream_info['is_live']} | "
        f"Độ phân giải: {stream_info['width']}x{stream_info['height']} | "
        f"ROI: {roi_state['label']}"
    )

    cap = open_stream_capture(stream_info["stream_url"])
    if not cap.isOpened():
        raise RuntimeError("OpenCV không mở được stream URL từ YouTube.")

    native_fps = cap.get(cv2.CAP_PROP_FPS)
    if not native_fps or native_fps <= 1 or native_fps > 120:
        native_fps = stream_info["fps"] or 25.0
    frame_delay = 0.0 if (stream_info["is_live"] or args.sync) else (1.0 / native_fps)

    frame_lock = threading.Lock()
    state_lock = threading.Lock()
    latest_frame: dict[str, np.ndarray | None] = {"frame": None}
    latest_frame_id = {"id": 0}
    latest_result: dict[str, FrameDetectionResult] = {"res": FrameDetectionResult()}
    recent_crops: deque[tuple[str, np.ndarray, str | None, np.ndarray | None]] = deque(maxlen=RECENT_PLATE_LIMIT)
    stop_event = threading.Event()
    event_filter = MultiPlateEventFilter(
        confirm_frames=args.confirm_frames,
        cooldown_sec=args.cooldown,
        min_conf=args.min_conf,
        window_sec=max(2.5, args.interval * (args.confirm_frames + 3)),
    )

    def _handle_confirmed(res: FrameDetectionResult, frame: np.ndarray) -> None:
        confirmed_items = event_filter.update(res.plates)
        vehicles = []
        if not args.no_gui and any(item.crop_image is not None and item.crop_image.size for item in confirmed_items):
            vehicle_detector = get_vehicle_detector()
            if vehicle_detector is not None:
                vehicles = vehicle_detector.predict(frame)
        for item in confirmed_items:
            if args.save_crops and item.crop_image is not None:
                item.cropped_image_path = save_plate_crop(
                    item.crop_image,
                    item.plate_text,
                    crop_dir=crop_dir,
                    fx=args.crop_fx,
                    fy=args.crop_fy,
                )
            ts_str = time.strftime("%H:%M:%S")
            if not args.no_gui and item.crop_image is not None and item.crop_image.size:
                vehicle = match_vehicle(item.bounds, vehicles)
                vehicle_type = VEHICLE_TYPES[vehicle.label] if vehicle is not None else None
                vehicle_crop = crop_vehicle(frame, vehicle)
                with state_lock:
                    for idx, (plate_text, _, previous_type, previous_crop) in enumerate(recent_crops):
                        if plate_text == item.plate_text:
                            if vehicle_crop is None:
                                vehicle_type, vehicle_crop = previous_type, previous_crop
                            del recent_crops[idx]
                            break
                    recent_crops.appendleft((
                        item.plate_text, item.crop_image.copy(), vehicle_type,
                        vehicle_crop.copy() if vehicle_crop is not None else None,
                    ))
            else:
                vehicle_type = None
            print(
                f"[REALTIME {ts_str}] Biển số: {item.plate_text} | "
                f"Conf: {item.confidence:.3f} | {res.processing_time_ms}ms"
                + (f" | Loại xe: {vehicle_type}" if vehicle_type else "")
                + (f" | Crop: {item.cropped_image_path}" if item.cropped_image_path else "")
            )

    def _ocr_worker() -> None:
        last_processed_id = -1
        while not stop_event.is_set():
            t0 = time.monotonic()
            with frame_lock:
                fid = latest_frame_id["id"]
                if latest_frame["frame"] is None or fid == last_processed_id:
                    frame_copy = None
                else:
                    frame_copy = latest_frame["frame"]
                    last_processed_id = fid

            if frame_copy is None:
                time.sleep(0.01)
                continue

            with state_lock:
                active_roi = roi_state["norm"]

            res = recognize_plates_in_frame(
                frame_copy,
                roi_norm=active_roi,
                max_plates=args.max_plates,
                show_raw=not args.only_valid_vn,
            )
            _handle_confirmed(res, frame_copy)

            with state_lock:
                latest_result["res"] = res

            if args.interval > 0:
                elapsed = time.monotonic() - t0
                if elapsed < args.interval:
                    stop_event.wait(args.interval - elapsed)

    worker: threading.Thread | None = None
    if not args.sync:
        worker = threading.Thread(target=_ocr_worker, daemon=True)
        worker.start()

    paused = False
    consecutive_failures = 0
    fps_counter = 0
    fps_timer = time.monotonic()
    measured_fps = native_fps
    current_frame: np.ndarray | None = None
    next_frame_at: float | None = None
    window_name = f"YouTube Realtime Plate Camera - {args.camera_id}"

    if not args.no_gui:
        cv2.namedWindow(window_name, cv2.WINDOW_NORMAL)
        cv2.resizeWindow(window_name, 1280, 720)

    try:
        while not stop_event.is_set():
            if not paused:
                if frame_delay and next_frame_at is not None:
                    # Bỏ qua các khung đã trễ lịch phát. Giới hạn mỗi lượt để vẫn nhận phím.
                    overdue = time.monotonic() - next_frame_at
                    for _ in range(min(5, int(overdue / frame_delay))):
                        if not cap.grab():
                            break
                        next_frame_at += frame_delay
                ok, frame = cap.read()
                if not ok or frame is None:
                    next_frame_at = None
                    consecutive_failures += 1
                    if consecutive_failures >= 10:
                        if args.loop or stream_info["is_live"]:
                            print("[STREAM] Mất tín hiệu hoặc hết video, đang kết nối lại luồng YouTube...")
                            cap.release()
                            stream_info = resolve_youtube_stream(url, max_height=args.max_height)
                            cap = open_stream_capture(stream_info["stream_url"])
                            consecutive_failures = 0
                            continue
                        print("[STREAM] Đã phát hết video YouTube.")
                        break
                    time.sleep(0.03)
                    continue

                consecutive_failures = 0
                current_frame = frame
                if frame_delay:
                    if next_frame_at is None:
                        next_frame_at = time.monotonic()
                    next_frame_at += frame_delay

                if args.sync:
                    with state_lock:
                        active_roi = roi_state["norm"]
                    res = recognize_plates_in_frame(
                        frame,
                        roi_norm=active_roi,
                        max_plates=args.max_plates,
                        show_raw=not args.only_valid_vn,
                    )
                    _handle_confirmed(res, frame)
                    with state_lock:
                        latest_result["res"] = res
                else:
                    with frame_lock:
                        latest_frame["frame"] = frame
                        latest_frame_id["id"] += 1

                fps_counter += 1
                now_m = time.monotonic()
                if now_m - fps_timer >= 1.0:
                    measured_fps = fps_counter / (now_m - fps_timer)
                    fps_counter = 0
                    fps_timer = now_m

            if current_frame is not None and not args.no_gui:
                with state_lock:
                    res_copy = latest_result["res"]
                    crops_copy = recent_crops.copy()
                    active_roi = roi_state["norm"]
                    active_roi_label = roi_state["label"]

                annotated = draw_camera_overlay(
                    current_frame,
                    res_copy,
                    crops_copy,
                    roi_norm=active_roi,
                    roi_label=active_roi_label,
                    camera_label=args.camera_id,
                    stream_fps=measured_fps,
                    paused=paused,
                    hold_sec=args.hold_sec,
                )
                cv2.imshow(window_name, annotated)
                key = (cv2.waitKey(20) if paused else cv2.pollKey()) & 0xFF
                if key in (ord("q"), 27):
                    break
                if key == ord(" "):
                    paused = not paused
                    next_frame_at = None
                elif chr(key) in ROI_PRESETS:
                    label, norm = ROI_PRESETS[chr(key)]
                    with state_lock:
                        roi_state["norm"] = norm
                        roi_state["label"] = label
                    print(f"[ROI] Đã chuyển vùng tìm kiếm sang: {label}")
                elif key == ord("r"):
                    sel = cv2.selectROI(window_name, current_frame, fromCenter=False, showCrosshair=True)
                    next_frame_at = None
                    if sel[2] > 20 and sel[3] > 20:
                        fh, fw = current_frame.shape[:2]
                        custom_norm = (
                            round(sel[0] / fw, 3),
                            round(sel[1] / fh, 3),
                            round((sel[0] + sel[2]) / fw, 3),
                            round((sel[1] + sel[3]) / fh, 3),
                        )
                        with state_lock:
                            roi_state["norm"] = custom_norm
                            roi_state["label"] = f"CUSTOM {custom_norm}"
                        print(f"[ROI] Đã đặt vùng tìm kiếm tùy chọn: {custom_norm}")
                elif key == ord("s"):
                    next_frame_at = None
                    with state_lock:
                        active_roi = roi_state["norm"]
                    manual = recognize_plates_in_frame(
                        current_frame,
                        roi_norm=active_roi,
                        max_plates=args.max_plates,
                        show_raw=not args.only_valid_vn,
                    )
                    if not manual.plates:
                        print(f"[MANUAL SNAP] Không thấy biển số ({manual.processing_time_ms}ms)")
                    for item in manual.plates:
                        saved = (
                            save_plate_crop(
                                item.crop_image,
                                item.plate_text,
                                crop_dir=crop_dir,
                                fx=args.crop_fx,
                                fy=args.crop_fy,
                            )
                            if item.crop_image is not None
                            else None
                        )
                        print(
                            f"[MANUAL SNAP] Biển số: {item.plate_text} | "
                            f"Conf: {item.confidence:.3f} | Crop: {saved}"
                        )

            if next_frame_at is not None:
                remaining = next_frame_at - time.monotonic()
                if remaining > 0:
                    time.sleep(remaining)
            elif args.no_gui:
                time.sleep(0.005)

    except KeyboardInterrupt:
        print("\n[STOP] Đã dừng giả lập camera.")
    finally:
        stop_event.set()
        if worker is not None:
            worker.join(timeout=2.0)
        cap.release()
        if not args.no_gui:
            cv2.destroyAllWindows()


def build_arg_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description="Giả lập camera hiển thị NHIỀU biển số theo thời gian thực trực tiếp từ YouTube (1 file đơn lẻ)."
    )
    parser.add_argument("url", nargs="?", default="", help="Link video hoặc livestream YouTube (mặc định dùng YOUTUBE_URL trong file)")
    parser.add_argument("--camera-id", default="CAM_REALTIME", help="Tên camera hiển thị")
    parser.add_argument("--max-height", type=int, default=720, help="Độ phân giải tối đa của luồng YouTube (mặc định: 720, dùng 1080 để xem rõ biển nhỏ)")
    parser.add_argument("--max-plates", type=int, default=10, help="Số biển số tối đa đọc cùng lúc trong 1 khung hình (mặc định: 10)")
    parser.add_argument("--interval", type=float, default=0.0, help="Độ trễ giữa 2 lần OCR (mặc định: 0.0s để quét liên tục theo thời gian thực)")
    parser.add_argument("--hold-sec", type=float, default=0.8, help="Thời gian giữ khung biển số trên màn hình giữa các nhịp OCR (mặc định: 0.8s)")
    parser.add_argument("--sync", action="store_true", help="Chạy OCR đồng bộ trực tiếp từng frame (khung bám sát xe tuyệt đối)")
    parser.add_argument("--only-valid-vn", action="store_true", help="Chỉ vẽ khung các biển đã khớp chuẩn Việt Nam (ẩn khung đang đọc thô)")
    parser.add_argument("--confirm-frames", type=int, default=1, help="Số lần đọc trùng trước khi in log/lưu lịch sử (mặc định: 1 - hiện tức thì)")
    parser.add_argument("--cooldown", type=float, default=5.0, help="Thời gian chống lặp log cùng 1 biển số, tính bằng giây (mặc định: 5s)")
    parser.add_argument("--min-conf", type=float, default=DEFAULT_MIN_CONFIDENCE, help="Chỉ ghi nhận kết quả có độ tin cậy cao hơn ngưỡng (mặc định: 0.90)")
    parser.add_argument("--roi", default=DEFAULT_ROI, help="Vùng tìm kiếm chuẩn hóa x1,y1,x2,y2 hoặc 'full' (mặc định: toàn khung hình)")
    parser.add_argument("--save-crops", action="store_true", help="Lưu ảnh crop các biển số đã ghi nhận")
    parser.add_argument("--crop-dir", default="crops", help="Thư mục lưu ảnh crop (mặc định: ./crops)")
    parser.add_argument("--crop-fx", type=float, default=1.2, help="Tỉ lệ phóng ngang khi lưu ảnh crop")
    parser.add_argument("--crop-fy", type=float, default=1.2, help="Tỉ lệ phóng dọc khi lưu ảnh crop")
    parser.add_argument("--loop", action="store_true", help="Tự động phát lặp lại khi hết video")
    parser.add_argument("--no-gui", action="store_true", help="Chỉ in log ra terminal, không mở cửa sổ OpenCV")
    return parser


if __name__ == "__main__":
    run_youtube_camera_simulator(build_arg_parser().parse_args())
