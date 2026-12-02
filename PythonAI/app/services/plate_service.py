import re
import time
import uuid
from dataclasses import dataclass
from pathlib import Path

import cv2
import numpy as np

try:
    from open_image_models import create_detector
except ImportError:  # pragma: no cover
    create_detector = None

try:
    from fast_plate_ocr import LicensePlateRecognizer
except ImportError:  # pragma: no cover
    LicensePlateRecognizer = None

try:
    import easyocr
except ImportError:  # pragma: no cover
    easyocr = None


MODEL_VERSION = "yolov9-fast-plate-ocr-v4"
DETECTOR_MODEL_NAME = "yolo-v9-s-608-license-plate-end2end"
OCR_MODEL_NAME = "cct-s-v2-global-model"

_detector = None
_plate_ocr = None
_reader = None

_DETECTOR_CONF_THRESH = 0.25
_ALLOWED_CHARS = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-."
_DIGIT_FIXES = str.maketrans("ODQILZBSG", "000112856")

# Kích thước biển số Việt Nam (cm)
_PLATE_SINGLE_W_CM = 47.0
_PLATE_SINGLE_H_CM = 12.0
_PLATE_TWO_W_CM = 20.0
_PLATE_TWO_H_CM = 28.0

# Ngưỡng phân loại biển 1 hàng / 2 hàng theo aspect ratio (w/h)
_SINGLE_ROW_ASPECT_MIN = 2.5


@dataclass(frozen=True)
class TextBox:
    text: str
    confidence: float
    bounds: tuple[int, int, int, int]
    polygon: tuple[tuple[int, int], ...] | None = None

    @property
    def width(self):
        return self.bounds[2] - self.bounds[0]

    @property
    def height(self):
        return self.bounds[3] - self.bounds[1]


@dataclass(frozen=True)
class Plate:
    text: str
    confidence: float
    boxes: tuple[TextBox, ...]
    crop_image: np.ndarray | None = None


# ---------------------------------------------------------------------------
# Model loading (lazy singleton)
# ---------------------------------------------------------------------------

def get_plate_detector():
    global _detector
    if _detector is None and create_detector is not None:
        _detector = create_detector(
            DETECTOR_MODEL_NAME,
            conf_thresh=_DETECTOR_CONF_THRESH,
            providers=["CPUExecutionProvider"],
        )
    return _detector


def get_plate_ocr():
    global _plate_ocr
    if _plate_ocr is None and LicensePlateRecognizer is not None:
        _plate_ocr = LicensePlateRecognizer(
            hub_ocr_model=OCR_MODEL_NAME,
            device="cpu",
            providers=["CPUExecutionProvider"],
        )
    return _plate_ocr


def get_easyocr_reader():
    global _reader
    if _reader is None and easyocr is not None:
        _reader = easyocr.Reader(["en"], gpu=False)
    return _reader


# ---------------------------------------------------------------------------
# Tiện ích chung
# ---------------------------------------------------------------------------

def preprocess_image(image: np.ndarray) -> np.ndarray:
    gray = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY) if image.ndim == 3 else image
    enhanced = cv2.createCLAHE(clipLimit=2.0, tileGridSize=(8, 8)).apply(gray)
    return cv2.GaussianBlur(enhanced, (3, 3), 0)


def clean_text(text: str) -> str:
    return re.sub(r"[^A-Z0-9]", "", text.upper())


def detect_plate_layout(bounds: tuple[int, int, int, int]) -> str:
    """Phân loại biển 1 hàng / 2 hàng dựa trên aspect ratio."""
    x1, y1, x2, y2 = bounds
    w = max(1, x2 - x1)
    h = max(1, y2 - y1)
    return "single_row" if (w / h) >= _SINGLE_ROW_ASPECT_MIN else "two_row"


def plate_real_size_cm(layout: str) -> tuple[float, float]:
    return (_PLATE_SINGLE_W_CM, _PLATE_SINGLE_H_CM) if layout == "single_row" \
        else (_PLATE_TWO_W_CM, _PLATE_TWO_H_CM)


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


def normalize_vietnamese_plate(
    text: str, layout: str = "auto"
) -> tuple[str, int] | None:
    """Chuẩn hóa biển VN. Hỗ trợ cả 1 hàng và 2 hàng (thử đảo thứ tự nếu OCR đọc sai)."""
    cleaned = clean_text(text)
    if len(cleaned) < 7:
        return None

    candidates: list[tuple[str, int]] = []

    # Thử split tự nhiên (prefix 3 hoặc 4 ký tự)
    for size in (3, 4):
        parsed = plate_from_parts(cleaned[:size], cleaned[size:])
        if parsed is not None:
            candidates.append(parsed)

    # Với biển 2 hàng, OCR có thể đọc hàng dưới trước → thử đảo
    if layout in ("two_row", "auto"):
        for size in (3, 4):
            if len(cleaned) <= size:
                continue
            swapped = cleaned[size:] + cleaned[:size]
            parsed = plate_from_parts(swapped[:size], swapped[size:])
            if parsed is not None:
                candidates.append(parsed)

    if not candidates:
        return None
    return min(candidates, key=lambda result: result[1])


# ---------------------------------------------------------------------------
# Perspective Transform & Deskew
# ---------------------------------------------------------------------------

def _order_quad_points(pts: np.ndarray) -> np.ndarray:
    pts = np.asarray(pts, dtype=np.float32).reshape(4, 2)
    s = pts.sum(axis=1)
    d = np.diff(pts, axis=1).reshape(-1)
    tl, br = pts[np.argmin(s)], pts[np.argmax(s)]
    tr, bl = pts[np.argmin(d)], pts[np.argmax(d)]

    # Validate: cạnh trên và cạnh dưới phải tương đương, nếu không thì hoán đổi TR↔BL
    w_top = float(np.linalg.norm(tr - tl))
    w_bot = float(np.linalg.norm(br - bl))
    if w_top < 0.3 * max(w_bot, 1.0) or w_bot < 0.3 * max(w_top, 1.0):
        tr, bl = bl, tr
    return np.array([tl, tr, br, bl], dtype=np.float32)


def _quad_angles_valid(quad: np.ndarray, min_deg: float = 68.0, max_deg: float = 112.0) -> bool:
    pts = _order_quad_points(quad)
    for i in range(4):
        p_prev = pts[(i - 1) % 4]
        p_curr = pts[i]
        p_next = pts[(i + 1) % 4]
        v1 = p_prev - p_curr
        v2 = p_next - p_curr
        n1 = float(np.linalg.norm(v1))
        n2 = float(np.linalg.norm(v2))
        if n1 < 8.0 or n2 < 8.0:
            return False
        cos_val = float(np.clip(np.dot(v1, v2) / (n1 * n2), -1.0, 1.0))
        deg = float(np.degrees(np.arccos(cos_val)))
        if not (min_deg <= deg <= max_deg):
            return False
    return True


def _warp_quad(image: np.ndarray, quad: np.ndarray, pad_out: float = 0.02) -> np.ndarray | None:
    if not _quad_angles_valid(quad):
        return None
    tl, tr, br, bl = _order_quad_points(quad)
    width = int(round(max(np.linalg.norm(tr - tl), np.linalg.norm(br - bl))))
    height = int(round(max(np.linalg.norm(bl - tl), np.linalg.norm(br - tr))))
    if width < 24 or height < 12:
        return None
    aspect = width / float(height)
    # Hạ ngưỡng dưới xuống 0.6 để chấp nhận biển 2 hàng (aspect ~0.71)
    if not (0.6 <= aspect <= 6.2):
        return None

    if pad_out > 0:
        center = (tl + tr + br + bl) / 4.0
        scale = 1.0 + pad_out
        tl = center + (tl - center) * scale
        tr = center + (tr - center) * scale
        br = center + (br - center) * scale
        bl = center + (bl - center) * scale

    dst = np.array(
        [[0, 0], [width - 1, 0], [width - 1, height - 1], [0, height - 1]],
        dtype=np.float32,
    )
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
    touched = int(bx <= 1) + int(by <= 1) + int(bx + bw >= img_w - 1) + int(by + bh >= img_h - 1)
    if touched >= 3:
        return None, 0.0

    rect = cv2.minAreaRect(hull)
    (_, _), (rw, rh), _ = rect
    rect_area = rw * rh
    if rect_area <= 0 or (area / rect_area) < 0.80:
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
                # Hạ ngưỡng dưới xuống 0.6 cho biển 2 hàng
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

    edges = cv2.Canny(blurred, 60, 160)
    edge_mask = cv2.morphologyEx(edges, cv2.MORPH_CLOSE, k_open, iterations=1)

    best_quad: np.ndarray | None = None
    best_score = 0.0

    for mask, mode in ((bright_mask, cv2.RETR_EXTERNAL), (edge_mask, cv2.RETR_LIST)):
        contours, _ = cv2.findContours(mask, mode, cv2.CHAIN_APPROX_SIMPLE)
        contours = sorted(contours, key=cv2.contourArea, reverse=True)[:15]
        for cnt in contours:
            quad, score = _quad_from_contour(cnt, img_w, img_h)
            if quad is not None and score > best_score:
                best_quad = quad
                best_score = score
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
    cos_a = abs(matrix[0, 0])
    sin_a = abs(matrix[0, 1])
    new_w = int(round(h * sin_a + w * cos_a))
    new_h = int(round(h * cos_a + w * sin_a))
    matrix[0, 2] += (new_w / 2.0) - cx
    matrix[1, 2] += (new_h / 2.0) - cy
    return cv2.warpAffine(
        image, matrix, (new_w, new_h), flags=cv2.INTER_CUBIC, borderMode=cv2.BORDER_REPLICATE
    )


def _estimate_angle_from_bars(gray_region: np.ndarray) -> float | None:
    """Ước lượng góc nghiêng từ dải ký tự tối trong một vùng ảnh xám."""
    if gray_region.size == 0 or gray_region.shape[0] < 12 or gray_region.shape[1] < 20:
        return None
    _, inv = cv2.threshold(gray_region, 0, 255, cv2.THRESH_BINARY_INV | cv2.THRESH_OTSU)
    kx = max(5, int(round(gray_region.shape[1] * 0.12)))
    kernel = cv2.getStructuringElement(cv2.MORPH_RECT, (kx, 3))
    bars = cv2.dilate(inv, kernel, iterations=1)
    contours, _ = cv2.findContours(bars, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE)
    core_area = float(gray_region.shape[0] * gray_region.shape[1])
    angles, weights = [], []
    for cnt in contours:
        area = cv2.contourArea(cnt)
        if area < 0.06 * core_area:
            continue
        rect = cv2.minAreaRect(cnt)
        (_, _), (rw, rh), _ = rect
        if max(rw, rh) / max(1.0, min(rw, rh)) >= 1.4:
            a = _normalize_min_area_angle(rect)
            if abs(a) <= 35.0:
                angles.append(a)
                weights.append(area)
    if not angles:
        return None
    return float(np.average(angles, weights=weights))


def _deskew_with_min_area_rect(
    image: np.ndarray,
    gray: np.ndarray,
    fallback_points: np.ndarray | None = None,
    layout: str = "auto",
) -> np.ndarray | None:
    h, w = gray.shape[:2]
    angle = None

    if layout == "two_row":
        # Với biển 2 hàng: ước lượng góc trên từng hàng riêng để tránh khối vuông gây sai
        top = gray[: h // 2, :]
        bot = gray[h // 2 :, :]
        angles = [a for a in (_estimate_angle_from_bars(top), _estimate_angle_from_bars(bot)) if a is not None]
        if angles:
            angle = float(np.mean(angles))
    else:
        y0, y1 = int(h * 0.14), int(h * 0.86)
        x0, x1 = int(w * 0.10), int(w * 0.90)
        angle = _estimate_angle_from_bars(gray[y0:y1, x0:x1])

    if angle is None and fallback_points is not None and len(fallback_points) >= 4:
        angle = _normalize_min_area_angle(cv2.minAreaRect(np.asarray(fallback_points, dtype=np.float32)))

    if angle is None or abs(angle) < 2.0 or abs(angle) > 35.0:
        return None
    return _rotate_bound(image, angle)


def rectify_plate_crop(
    image: np.ndarray,
    fallback_points: np.ndarray | None = None,
    layout: str = "auto",
) -> tuple[np.ndarray, bool]:
    """Kéo phẳng vùng biển số bằng Canny + approxPolyDP hoặc minAreaRect."""
    if image.size == 0:
        return image, False
    gray = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY) if image.ndim == 3 else image

    quad = _find_plate_quad(gray)
    if quad is not None:
        warped = _warp_quad(image, quad)
        if warped is not None:
            return warped, True

    deskewed = _deskew_with_min_area_rect(image, gray, fallback_points=fallback_points, layout=layout)
    if deskewed is not None:
        return deskewed, True

    return image, False


# ---------------------------------------------------------------------------
# Crop helpers (pad theo cm thực tế)
# ---------------------------------------------------------------------------

def _crop_with_cm_padding(
    image: np.ndarray,
    bounds: tuple[int, int, int, int],
    pad_cm: float = 1.5,
    layout: str = "auto",
) -> np.ndarray:
    """Crop vùng biển + pad theo cm thực tế (dựa trên kích thước biển VN)."""
    img_h, img_w = image.shape[:2]
    x1, y1, x2, y2 = bounds
    bw, bh = max(1, x2 - x1), max(1, y2 - y1)

    if layout == "auto":
        layout = detect_plate_layout(bounds)
    plate_w_cm, plate_h_cm = plate_real_size_cm(layout)

    px_per_cm_x = bw / plate_w_cm
    px_per_cm_y = bh / plate_h_cm
    pad_x = int(round(pad_cm * px_per_cm_x))
    pad_y = int(round(pad_cm * px_per_cm_y))

    return image[max(0, y1 - pad_y):min(img_h, y2 + pad_y),
                 max(0, x1 - pad_x):min(img_w, x2 + pad_x)]


def _crop_tight(image: np.ndarray, bounds: tuple[int, int, int, int]) -> np.ndarray:
    img_h, img_w = image.shape[:2]
    x1, y1, x2, y2 = bounds
    return image[max(0, y1):min(img_h, y2), max(0, x1):min(img_w, x2)]


# ---------------------------------------------------------------------------
# Tách biển 2 hàng
# ---------------------------------------------------------------------------

def split_two_row_plate(crop: np.ndarray) -> tuple[np.ndarray, np.ndarray] | None:
    """Tách biển 2 hàng thành (hàng trên, hàng dưới) bằng projection profile."""
    if crop.size == 0 or crop.shape[0] < 20:
        return None
    gray = cv2.cvtColor(crop, cv2.COLOR_BGR2GRAY) if crop.ndim == 3 else crop
    _, inv = cv2.threshold(gray, 0, 255, cv2.THRESH_BINARY_INV | cv2.THRESH_OTSU)
    row_sum = inv.sum(axis=1).astype(np.float64)
    if row_sum.max() <= 0:
        return None
    threshold = row_sum.max() * 0.10
    in_text = row_sum > threshold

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
    # Gap phải đủ lớn để coi là khoảng trống giữa 2 hàng
    if (best_gap[1] - best_gap[0]) < max(3, int(0.03 * crop.shape[0])):
        return None
    split_y = (best_gap[0] + best_gap[1]) // 2
    top = crop[:split_y]
    bot = crop[split_y:]
    if top.size == 0 or bot.size == 0:
        return None
    return top, bot


# ---------------------------------------------------------------------------
# OCR helpers
# ---------------------------------------------------------------------------

def _ocr_single_crop(ocr, crop: np.ndarray) -> tuple[str, float] | None:
    """Chạy fast-plate-ocr trên 1 crop, trả về (raw_text, ocr_conf)."""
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


def _recognize_with_fast_plate_ocr(
    ocr,
    crop: np.ndarray,
    bounds: tuple[int, int, int, int],
    det_conf: float = 1.0,
    layout: str = "auto",
) -> Plate | None:
    if crop.size == 0:
        return None

    if layout == "auto":
        layout = detect_plate_layout(bounds)

    # Biển 2 hàng: tách 2 hàng, OCR riêng rồi ghép
    if layout == "two_row":
        parts = split_two_row_plate(crop)
        if parts is not None:
            top, bot = parts
            top_res = _ocr_single_crop(ocr, top)
            bot_res = _ocr_single_crop(ocr, bot)
            if top_res and bot_res:
                combined_raw = top_res[0] + bot_res[0]
                ocr_conf = (top_res[1] + bot_res[1]) / 2.0
                parsed = normalize_vietnamese_plate(combined_raw, layout="two_row")
                if parsed:
                    text, edits = parsed
                    combined_conf = max(0.0, min(1.0, ocr_conf * (0.85 + 0.15 * min(1.0, det_conf)) - 0.08 * edits))
                    box = TextBox(text, combined_conf, bounds)
                    return Plate(text, combined_conf, (box,), crop_image=crop)
            # Nếu tách thất bại → fallback đọc gộp
        # fallthrough: đọc gộp như 1 hàng

    res = _ocr_single_crop(ocr, crop)
    if res is None:
        return None
    raw_text, ocr_conf = res
    parsed = normalize_vietnamese_plate(raw_text, layout=layout)
    if not parsed:
        return None
    text, edits = parsed
    combined_conf = max(0.0, min(1.0, ocr_conf * (0.85 + 0.15 * min(1.0, det_conf)) - 0.08 * edits))
    box = TextBox(text, combined_conf, bounds)
    return Plate(text, combined_conf, (box,), crop_image=crop)


# ---------------------------------------------------------------------------
# Pipeline chính
# ---------------------------------------------------------------------------

def _detect_with_yolo_and_fast_ocr(image: np.ndarray) -> list[Plate]:
    detector = get_plate_detector()
    ocr = get_plate_ocr()
    if detector is None or ocr is None:
        return []

    img_h, img_w = image.shape[:2]
    detections = detector.predict(image)

    if detections:
        def _foreground_score(det) -> float:
            bb = det.bounding_box
            area = max(1, (min(img_w, int(bb.x2)) - max(0, int(bb.x1)))
                       * (min(img_h, int(bb.y2)) - max(0, int(bb.y1))))
            return area * (0.5 + 0.5 * float(det.confidence))

        detections = sorted(detections, key=_foreground_score, reverse=True)

        for det in detections[:5]:
            bb = det.bounding_box
            bounds = (
                max(0, int(bb.x1)),
                max(0, int(bb.y1)),
                min(img_w, int(bb.x2)),
                min(img_h, int(bb.y2)),
            )
            if bounds[2] <= bounds[0] or bounds[3] <= bounds[1]:
                continue

            det_conf = float(det.confidence)
            layout = detect_plate_layout(bounds)

            # Crop sát biển cho OCR
            tight_crop = _crop_tight(image, bounds)
            # Crop rộng 1.5 cm mỗi phía cho perspective transform + lưu file
            padded_crop = _crop_with_cm_padding(image, bounds, pad_cm=1.5, layout=layout)

            # 1) OCR trên crop sát (thường chính xác nhất)
            tight_plate = _recognize_with_fast_plate_ocr(ocr, tight_crop, bounds, det_conf, layout)

            # 2) Thử rectify + OCR trên crop rộng
            rectified_crop, changed = rectify_plate_crop(padded_crop, layout=layout)
            rect_plate = (
                _recognize_with_fast_plate_ocr(ocr, rectified_crop, bounds, det_conf, layout)
                if changed else None
            )

            # 3) OCR trên crop rộng gốc (chưa rectify)
            padded_plate = _recognize_with_fast_plate_ocr(ocr, padded_crop, bounds, det_conf, layout)

            # Chọn kết quả tốt nhất: ưu tiên cùng text, conf cao, ảnh crop đẹp
            candidates = [p for p in (tight_plate, rect_plate, padded_plate) if p is not None]
            if not candidates:
                continue

            # Gom theo text, lấy conf cao nhất mỗi text
            best_by_text: dict[str, Plate] = {}
            for p in candidates:
                prev = best_by_text.get(p.text)
                if prev is None or p.confidence > prev.confidence:
                    best_by_text[p.text] = p

            # Chọn text có conf cao nhất; nếu hòa, ưu tiên bản có crop rectified
            ranked = sorted(best_by_text.values(), key=lambda p: p.confidence, reverse=True)
            best = ranked[0]
            # Nếu best đến từ tight_plate nhưng rect_plate cùng text và conf tương đương → dùng ảnh rectified đẹp hơn
            if rect_plate is not None and rect_plate.text == best.text \
                    and rect_plate.confidence + 0.03 >= best.confidence:
                best = Plate(best.text, max(best.confidence, rect_plate.confidence),
                             best.boxes, crop_image=rectified_crop)
            elif best.crop_image is None:
                best = Plate(best.text, best.confidence, best.boxes,
                             crop_image=rectified_crop if changed else padded_crop)

            return [best]

    # Fallback: ảnh đã là crop biển sẵn
    full_bounds = (0, 0, img_w, img_h)
    layout = detect_plate_layout(full_bounds)
    rectified, changed = rectify_plate_crop(image, layout=layout)
    if changed:
        p_rect = _recognize_with_fast_plate_ocr(ocr, rectified, full_bounds, det_conf=0.95, layout=layout)
        if p_rect is not None:
            return [p_rect]
    p_raw = _recognize_with_fast_plate_ocr(ocr, image, full_bounds, det_conf=0.95, layout=layout)
    return [p_raw] if p_raw is not None else []


# ---------------------------------------------------------------------------
# EasyOCR fallback (giữ tương thích)
# ---------------------------------------------------------------------------

def to_text_boxes(results):
    boxes = []
    for points, raw_text, confidence in results:
        text = clean_text(raw_text)
        if not text:
            continue
        pts_arr = np.asarray(points, dtype=np.float32)
        x, y, w, h = cv2.boundingRect(pts_arr)
        if w > 0 and h > 0:
            poly = tuple((int(round(px)), int(round(py))) for px, py in pts_arr)
            boxes.append(TextBox(text, float(confidence), (x, y, x + w, y + h), poly))
    return boxes


def share_plate(prefix: TextBox, suffix: TextBox) -> bool:
    x1, y1, x2, y2 = prefix.bounds
    tx1, ty1, tx2, ty2 = suffix.bounds
    height = max(prefix.height, suffix.height)
    if height > 2 * min(prefix.height, suffix.height):
        return False
    horizontal_gap = tx1 - x2
    vertical_gap = ty1 - y2
    center_y_delta = abs((y1 + y2) - (ty1 + ty2)) / 2
    shared_width = min(x2, tx2) - max(x1, tx1)
    same_line = x1 < tx1 and -0.25 * height <= horizontal_gap <= 1.5 * height and center_y_delta <= 0.45 * height
    stacked = y1 < ty1 and -0.2 * height <= vertical_gap <= height and shared_width >= 0.5 * min(prefix.width, suffix.width)
    return same_line or stacked


def plate_candidates(boxes):
    candidates = []
    for box in boxes:
        parsed = normalize_vietnamese_plate(box.text)
        if parsed:
            text, edits = parsed
            candidates.append(Plate(text, max(0.0, box.confidence - 0.08 * edits), (box,)))

        if len(box.text) not in (3, 4):
            continue
        for suffix in boxes:
            if not share_plate(box, suffix):
                continue
            parsed = plate_from_parts(box.text, suffix.text)
            if parsed:
                text, edits = parsed
                confidence = min(box.confidence, suffix.confidence) - 0.08 * edits
                candidates.append(Plate(text, max(0.0, confidence), (box, suffix)))
    return candidates


def crop_boxes(image, boxes, pad_x_ratio: float = 0.05, pad_y_ratio: float = 0.14):
    coords = [box.bounds for box in boxes]
    left = min(rect[0] for rect in coords)
    right = max(rect[2] for rect in coords)
    top = min(rect[1] for rect in coords)
    bottom = max(rect[3] for rect in coords)
    pad_x = max(2, round((right - left) * pad_x_ratio))
    pad_y = max(2, round((bottom - top) * pad_y_ratio))
    return image[max(0, top - pad_y):bottom + pad_y, max(0, left - pad_x):right + pad_x]


def _detect_with_easyocr_fallback(image: np.ndarray) -> tuple[list[Plate], np.ndarray]:
    reader = get_easyocr_reader()
    if reader is None:
        return [], image

    working_image = image
    gray = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY)
    boxes = to_text_boxes(reader.readtext(preprocess_image(image)))
    candidates = plate_candidates(boxes)

    if not candidates:
        boxes = to_text_boxes(reader.readtext(gray))
        candidates = plate_candidates(boxes)

    if not candidates:
        rectified, changed = rectify_plate_crop(image)
        if changed:
            boxes = to_text_boxes(reader.readtext(preprocess_image(rectified)))
            candidates = plate_candidates(boxes)
            if candidates:
                working_image = rectified

    return candidates, working_image


def best_readings(candidates):
    best_by_text = {}
    for candidate in candidates:
        previous = best_by_text.get(candidate.text)
        if previous is None or candidate.confidence > previous.confidence:
            best_by_text[candidate.text] = candidate
    return sorted(best_by_text.values(), key=lambda candidate: candidate.confidence, reverse=True)


# ---------------------------------------------------------------------------
# Lưu crop (có resize fx, fy)
# ---------------------------------------------------------------------------

def save_plate_crop(
    image,
    plate: Plate,
    fx: float = 1.2,
    fy: float = 1.2,
    jpeg_quality: int = 90,
):
    crop = plate.crop_image if plate.crop_image is not None and plate.crop_image.size > 0 \
        else crop_boxes(image, plate.boxes)
    if crop.size == 0:
        return None

    if fx != 1.0 or fy != 1.0:
        h, w = crop.shape[:2]
        new_w = max(1, int(round(w * fx)))
        new_h = max(1, int(round(h * fy)))
        if fx >= 1.0 and fy >= 1.0:
            interp = cv2.INTER_CUBIC
        elif fx < 1.0 and fy < 1.0:
            interp = cv2.INTER_AREA
        else:
            interp = cv2.INTER_LINEAR
        crop = cv2.resize(crop, (new_w, new_h), interpolation=interp)

    folder = Path(__file__).resolve().parent.parent / "static" / "crops"
    folder.mkdir(parents=True, exist_ok=True)
    name = f"crop_{uuid.uuid4().hex}.jpg"
    ok = cv2.imwrite(str(folder / name), crop, [cv2.IMWRITE_JPEG_QUALITY, jpeg_quality])
    return f"/static/crops/{name}" if ok else None


# ---------------------------------------------------------------------------
# Entry point
# ---------------------------------------------------------------------------

def detect_and_ocr_license_plate(
    image_bytes: bytes,
    save_crop: bool = True,
    crop_fx: float = 1.2,
    crop_fy: float = 1.2,
) -> dict:
    started = time.monotonic()

    def response(plate=None, crop=None, error=None):
        return {
            "detected": plate is not None,
            "plate_text": plate.text if plate else None,
            "confidence": round(plate.confidence, 3) if plate else 0.0,
            "cropped_image_reference": crop,
            "model_version": MODEL_VERSION,
            "processing_time_ms": round((time.monotonic() - started) * 1000),
            "error_code": error,
        }

    if not image_bytes:
        return response(error="INVALID_IMAGE")
    image = cv2.imdecode(np.frombuffer(image_bytes, dtype=np.uint8), cv2.IMREAD_COLOR)
    if image is None:
        return response(error="INVALID_IMAGE")

    working_image = image
    candidates = _detect_with_yolo_and_fast_ocr(image)

    if not candidates:
        candidates, working_image = _detect_with_easyocr_fallback(image)

    if not candidates:
        return response(error="NO_LICENSE_PLATE")

    ranked = best_readings(candidates)
    plate = ranked[0]
    if len(ranked) > 1 and plate.confidence - ranked[1].confidence < 0.08:
        return response(error="OCR_LOW_CONFIDENCE")

    crop = None
    if save_crop:
        try:
            crop = save_plate_crop(working_image, plate, fx=crop_fx, fy=crop_fy)
        except (OSError, cv2.error):
            pass
    return response(plate, crop)