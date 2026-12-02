import unittest
from unittest.mock import patch

import cv2
import numpy as np

from app.services import plate_service


def detection(left, top, width, height, text, confidence):
    right, bottom = left + width, top + height
    return ([[left, top], [right, top], [right, bottom], [left, bottom]], text, confidence)


class PlateSelectionTests(unittest.TestCase):
    def test_single_plate_does_not_include_background_text(self):
        boxes = plate_service.to_text_boxes([
            detection(5, 22, 100, 16, "RANGE ROVER", 0.97),
            detection(2, 65, 25, 15, "63D", 0.94),
            detection(100, 135, 152, 35, "30K-899.99", 0.59),
        ])
        candidates = plate_service.plate_candidates(boxes)

        self.assertEqual([(plate.text, plate.boxes) for plate in candidates], [
            ("30K89999", (boxes[2],)),
        ])
        image = np.zeros((240, 340, 3), dtype=np.uint8)
        crop = plate_service.crop_boxes(image, candidates[0].boxes)
        self.assertLess(crop.shape[0], 50)

    def test_two_rows_are_joined_only_when_aligned_and_close(self):
        boxes = plate_service.to_text_boxes([
            detection(110, 50, 100, 34, "29-B1", 0.96),
            detection(95, 98, 130, 32, "123.45", 0.95),
            detection(250, 84, 70, 27, "56789", 0.98),
        ])
        candidates = plate_service.plate_candidates(boxes)

        self.assertEqual([plate.text for plate in candidates], ["29B112345"])

    def test_prefix_and_suffix_from_separate_areas_are_rejected(self):
        boxes = plate_service.to_text_boxes([
            detection(26, 12, 45, 20, "63D", 0.91),
            detection(115, 104, 90, 24, "899.99", 0.94),
        ])
        self.assertEqual(plate_service.plate_candidates(boxes), [])

    def test_ambiguous_plates_are_not_returned_as_a_single_plate(self):
        detections = [
            detection(20, 28, 140, 32, "30K-899.99", 0.93),
            detection(220, 60, 145, 35, "51A-123.45", 0.90),
        ]
        fixture = cv2.imencode(".png", np.zeros((120, 390, 3), dtype=np.uint8))[1].tobytes()
        with patch.object(plate_service, "get_easyocr_reader") as get_reader:
            get_reader.return_value.readtext.return_value = detections
            result = plate_service.detect_and_ocr_license_plate(fixture, save_crop=False)

        self.assertFalse(result["detected"])
        self.assertIsNone(result["plate_text"])
        self.assertEqual(result["error_code"], "OCR_LOW_CONFIDENCE")

    def test_conflicting_reread_cannot_replace_valid_plate(self):
        box = plate_service.to_text_boxes([
            detection(20, 15, 140, 30, "30K-899.99", 0.60)
        ])[0]
        plate = plate_service.plate_candidates([box])[0]
        with patch.object(plate_service, "get_easyocr_reader") as get_reader:
            reader = get_reader.return_value
            reader.recognize.return_value = [(None, "30K-988.99", 0.99)]
            result = plate_service.reread_plate(reader, np.zeros((80, 180), dtype=np.uint8), plate)

        self.assertEqual(result, plate)
