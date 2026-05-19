import torch
from ultralytics import YOLO

def main():
    model = YOLO("models/best.pt")
    model.export(format='onnx')
    
if __name__ == "__main__":
    main()