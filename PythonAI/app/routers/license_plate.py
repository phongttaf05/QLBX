from fastapi import APIRouter, UploadFile, File, Form
from typing import Optional
from app.services.plate_service import (
    MODEL_VERSION,
    create_detector,
    LicensePlateRecognizer,
    detect_and_ocr_license_plate,
)

router = APIRouter(prefix="/api/ai", tags=["AI Recognition"])

@router.get("/health")
async def health_check():
    """
    Kiểm tra trạng thái hoạt động của dịch vụ AI FastAPI
    """
    active_engine = (
        "YOLOv9 + Perspective Transform + fast-plate-ocr"
        if (create_detector is not None and LicensePlateRecognizer is not None)
        else "EasyOCR Fallback (chưa cài open-image-models / fast-plate-ocr)"
    )
    return {
        "status": "UP",
        "service": "License Plate Recognition Service",
        "engine": active_engine,
        "version": "2.0.0"
    }

@router.post("/license-plate")
async def recognize_license_plate(
    image: Optional[UploadFile] = File(None),
    camera_id: Optional[int] = Form(None),
    gate_type: Optional[str] = Form(None),
    request_id: Optional[str] = Form(None)
):
    """
    Endpoint nhận diện biển số xe:
    - Nhận file ảnh từ request multipart/form-data
    - Tiền xử lý, trích xuất OCR và chuẩn hóa biển số Việt Nam
    - Trả về JSON theo đúng định dạng Phần 8 của tài liệu đặc tả
    """
    if image is None:
        return {
            "detected": False,
            "plate_text": None,
            "confidence": 0.0,
            "cropped_image_reference": None,
            "model_version": MODEL_VERSION,
            "processing_time_ms": 0,
            "error_code": "INVALID_IMAGE"
        }

    try:
        contents = await image.read()
        if not contents or len(contents) == 0:
            return {
                "detected": False,
                "plate_text": None,
                "confidence": 0.0,
                "cropped_image_reference": None,
                "model_version": MODEL_VERSION,
                "processing_time_ms": 0,
                "error_code": "INVALID_IMAGE"
            }

        result = detect_and_ocr_license_plate(contents, save_crop=True)
        return result

    except Exception as e:
        return {
            "detected": False,
            "plate_text": None,
            "confidence": 0.0,
            "cropped_image_reference": None,
            "model_version": MODEL_VERSION,
            "processing_time_ms": 0,
            "error_code": f"INTERNAL_AI_ERROR: {str(e)}"
        }
