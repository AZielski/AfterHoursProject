import hashlib
import json
import os
import time
import uuid
from playwright.sync_api import Playwright, APIRequestContext

API_URL = os.getenv("API_URL", "https://localhost:7518")

PNG_1PX = bytes.fromhex(
    "89504e470d0a1a0a0000000d4948445200000001000000010806000000"
    "1f15c4890000000d49444154789c6360000002000154a24f5d0000000049454e44ae426082")


def api_as(playwright: Playwright, username: str) -> APIRequestContext:
    """Client API with header X-Dev-User (works only on Development)."""
    return playwright.request.new_context(
        base_url=API_URL,
        ignore_https_errors=True,
        extra_http_headers={"X-Dev-User": username},
    )


def create_report(api: APIRequestContext) -> int:
    """POST /reports: multipart with a `metadata` JSON field (CreateReportMetadata) and a `file`."""
    now = time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())
    metadata = {
        "clientReportId": str(uuid.uuid4()),
        "capturedAtUtc": now,
        "latitude": 52.2297,
        "longitude": 21.0122,
        "gpsAccuracyMeters": 5.0,
        "altitudeMeters": None,
        "locationTimestampUtc": now,
        "locationFromMockProvider": False,
        "description": "Test E2E - dron nad blokiem",
        "mediaSha256": hashlib.sha256(PNG_1PX).hexdigest(),
        "mediaDurationSeconds": None,
        "deviceModel": "pytest",
        "appVersion": "e2e",
    }
    resp = api.post("/reports", multipart={
        "metadata": json.dumps(metadata),
        "file": {"name": "niebo.png", "mimeType": "image/png", "buffer": PNG_1PX},
    })
    assert resp.ok, f"{resp.status} {resp.text()}"
    return resp.json()["id"]


def wait_for_classification(api: APIRequestContext, report_id: int, timeout_s: float = 20) -> dict:
    """Classification is asynchronous (queue + BackgroundService)."""
    deadline = time.time() + timeout_s
    
    while time.time() < deadline:
        items = api.get("/panel/classifications?state=pending&source=report").json()
        match = next((i for i in items if i["reportId"] == report_id), None)
        if match:
            return match
        
        time.sleep(0.5)
    raise TimeoutError(f"Brak klasyfikacji dla zgłoszenia {report_id}")