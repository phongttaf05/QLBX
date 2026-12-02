import asyncio
import base64
import contextlib
import json
import logging
import threading
from uuid import UUID, uuid4

import cv2
from fastapi import APIRouter, Path, Response
from fastapi.responses import StreamingResponse
from pydantic import BaseModel
from starlette.concurrency import run_in_threadpool

from app.services import youtube_camera_sim as camera


router = APIRouter(prefix="/api/ai", tags=["YouTube gate"])
logger = logging.getLogger(__name__)
inference_lock = threading.Lock()
MAX_STREAMS = asyncio.Semaphore(2)
paused_captures: dict[UUID, asyncio.Event] = {}
parked_revision = 0
parked_plates: frozenset[str] = frozenset()


class GateQueue:
    """Track every plate queued during one camera run, independently of the crop gallery."""

    def __init__(self, entry):
        self.entry = entry
        self.seen = set()

    def excluded(self):
        return self.seen.copy()

    def enqueue(self, readings):
        queued = []
        for reading in readings:
            plate = json.loads(reading)["plate"]
            if plate in self.seen:
                continue
            self.seen.add(plate)
            queued.append(reading)
        return queued


active_queues: set[GateQueue] = set()


class ParkedPlates(BaseModel):
    revision: int
    plates: list[str]


def jpeg(image, quality):
    ok, data = cv2.imencode(".jpg", image, [cv2.IMWRITE_JPEG_QUALITY, quality])
    return base64.b64encode(data).decode("ascii") if ok else None


def message(**data):
    return json.dumps(data, ensure_ascii=False, separators=(",", ":")) + "\n"


def recognize(frame, events, media_time=None, excluded=frozenset()):
    with inference_lock:
        result = camera.recognize_plates_in_frame(frame, show_raw=False)
        candidates = [plate for plate in result.plates if plate.plate_text not in excluded]
        confirmed = [plate for plate in events.update(candidates, now=media_time)
                     if plate.crop_image is not None and plate.crop_image.size]
        if not confirmed:
            return []
        detector = camera.get_vehicle_detector()
        vehicles = detector.predict(frame) if detector is not None else []

    readings = []
    for plate in confirmed:
        vehicle = camera.match_vehicle(plate.bounds, vehicles)
        vehicle_photo = camera.crop_vehicle(frame, vehicle)
        vehicle_type = None
        if vehicle_photo is not None:
            vehicle_type = "motorcycle" if vehicle.label == "motorcycle" else "car"
        vehicle_jpeg = jpeg(vehicle_photo if vehicle_photo is not None else frame, 85)
        plate_jpeg = jpeg(plate.crop_image, 90)
        if vehicle_jpeg and plate_jpeg:
            readings.append(message(kind="capture", plate=plate.plate_text, confidence=plate.confidence,
                                    vehicleType=vehicle_type, photo=vehicle_jpeg, crop=plate_jpeg))
    return readings


def open_source(video_id):
    stream = camera.resolve_youtube_stream(f"https://www.youtube.com/watch?v={video_id}", max_height=720)
    cap = camera.open_stream_capture(stream["stream_url"])
    return cap, stream


def read_preview(cap, step):
    for _ in range(step - 1):
        if not cap.grab():
            return None
    ok, frame = cap.read()
    return frame if ok else None


def encode_preview(frame):
    h, w = frame.shape[:2]
    preview = cv2.resize(frame, (640, max(1, round(640 * h / w))), interpolation=cv2.INTER_AREA) if w > 640 else frame
    return jpeg(preview, 65)


async def capture_messages(readings, frame, pause_on_capture):
    if not pause_on_capture or not readings:
        for reading in readings:
            yield reading
        return

    still = encode_preview(frame)
    for reading in readings:
        hold_id = uuid4()
        release = asyncio.Event()
        paused_captures[hold_id] = release
        try:
            capture = json.loads(reading)
            capture.update(holdId=str(hold_id), still=still)
            yield message(**capture)
            while not release.is_set():
                try:
                    await asyncio.wait_for(release.wait(), timeout=10)
                except TimeoutError:
                    yield message(kind="heartbeat")
        finally:
            paused_captures.pop(hold_id, None)


async def stream_gate(video_id, pause_on_capture=False, skip_parked=False):
    if MAX_STREAMS.locked():
        yield message(kind="error", text="Đã có hai làn đang mở camera.")
        return

    async with MAX_STREAMS:
        cap = None
        pending = None
        analyzed_frame = None
        queue = GateQueue(skip_parked) if pause_on_capture else None
        if queue is not None:
            active_queues.add(queue)
        try:
            cap, source = await run_in_threadpool(open_source, video_id)
            if not cap.isOpened():
                yield message(kind="error", text="Không mở được nguồn camera YouTube.")
                return
            fps = cap.get(cv2.CAP_PROP_FPS)
            if not 1 < fps <= 120:
                fps = source["fps"]
            step = max(1, round(fps / 12))
            period = step / fps
            events = camera.MultiPlateEventFilter()
            clock = asyncio.get_running_loop()
            next_frame = clock.time()
            media_time = 0.0
            excluded = frozenset()
            while True:
                if pending is not None and pending.done():
                    readings = pending.result()
                    pending = None
                    if queue is not None:
                        readings = queue.enqueue(readings)
                    async with contextlib.aclosing(capture_messages(readings, analyzed_frame, pause_on_capture)) as captures:
                        async for reading in captures:
                            yield reading
                frame = await run_in_threadpool(read_preview, cap, step)
                if frame is None:
                    break
                if pending is None:
                    analyzed_frame = frame
                    detection_time = media_time if pause_on_capture else None
                    current = queue.excluded() if queue is not None else (parked_plates if skip_parked else frozenset())
                    events.rearm(excluded - current)
                    excluded = current
                    pending = asyncio.create_task(run_in_threadpool(recognize, frame, events, detection_time, excluded))
                yield message(kind="frame", jpeg=encode_preview(frame))
                media_time += period
                next_frame = max(clock.time() - period, next_frame + period)
                await asyncio.sleep(max(0, next_frame - clock.time()))
            if pending is not None:
                readings = await pending
                if queue is not None:
                    readings = queue.enqueue(readings)
                async with contextlib.aclosing(capture_messages(readings, analyzed_frame, pause_on_capture)) as captures:
                    async for reading in captures:
                        yield reading
            yield message(kind="end", text="Video đã phát hết.")
        except Exception:
            logger.exception("YouTube gate stream failed")
            yield message(kind="error", text="Không đọc được luồng camera YouTube.")
        finally:
            active_queues.discard(queue)
            if pending is not None and not pending.done():
                pending.cancel()
            if cap is not None:
                cap.release()


@router.get("/youtube-gate/{video_id}")
async def youtube_gate(video_id: str = Path(pattern=r"^[A-Za-z0-9_-]{11}$"), pause_on_capture: bool = False,
                       skip_parked: bool = False):
    return StreamingResponse(stream_gate(video_id, pause_on_capture, skip_parked), media_type="application/x-ndjson",
                             headers={"Cache-Control": "no-store", "X-Accel-Buffering": "no"})


@router.put("/youtube-gate/parked")
async def set_parked_plates(update: ParkedPlates):
    global parked_revision, parked_plates
    if update.revision >= parked_revision:
        parked_revision = update.revision
        current = frozenset(update.plates)
        for queue in active_queues:
            changed = parked_plates.symmetric_difference(current) if queue.entry else current - parked_plates
            queue.seen.difference_update(changed)
        parked_plates = current
    return Response(status_code=204)


@router.post("/youtube-gate/resume/{hold_id}")
async def resume_capture(hold_id: UUID):
    release = paused_captures.get(hold_id)
    if release is not None:
        release.set()
    return Response(status_code=204)
