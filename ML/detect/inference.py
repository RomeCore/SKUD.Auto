import torch
from ultralytics import YOLO

class PlateDetector:
    def __init__(self, model_path):
        self.model = YOLO(model_path)
        self.model.eval()

    def detect(self, image):
        return self.model.predict(
            image,
            conf=0.15,
            imgsz=640,
            device=0
        )

def main():
    model = YOLO("models/best.pt")
    model.predict(
        source="inference/",
        conf=0.25,
        save=True,
        imgsz=640,
        device=0
    )
    
if __name__ == "__main__":
    main()