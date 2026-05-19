import torch
from ultralytics import YOLO

def main():
    model = YOLO("yolo11m.pt")
    model.train(
        data="dataset/cars-combined.yaml",
        epochs=50,
        imgsz=640,
        batch=16,
        workers=4,
        device=0,
    )
    model.save("models/anpr 5.pt")

if __name__ == "__main__":
    main()