import os
from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware
from fastapi.staticfiles import StaticFiles
from app.routers import license_plate, youtube_gate

app = FastAPI(
    title="Smart Parking AI Service",
    description="Dịch vụ AI nhận diện biển số xe và xác thực sinh trắc học bãi xe thông minh",
    version="1.0.0"
)

# Cấu hình CORS để ASP.NET Core MVC hoặc client gọi sang thuận tiện
app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

# Mount thư mục lưu ảnh crop
static_dir = os.path.join(os.path.dirname(__file__), "static")
os.makedirs(os.path.join(static_dir, "crops"), exist_ok=True)
app.mount("/static", StaticFiles(directory=static_dir), name="static")

# Đăng ký các router
app.include_router(license_plate.router)
app.include_router(youtube_gate.router)

@app.get("/")
def root():
    return {
        "message": "Smart Parking AI Service is running.",
        "docs_url": "/docs",
        "health_check": "/api/ai/health"
    }

if __name__ == "__main__":
    import uvicorn
    uvicorn.run("app.main:app", host="0.0.0.0", port=8000, reload=True)
