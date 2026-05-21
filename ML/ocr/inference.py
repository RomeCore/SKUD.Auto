import torch
import torchvision.transforms as transforms
from PIL import Image
import json
import os

from ocr.model import CRNN
from ocr.config import Config
from ocr.train import decode_predictions


class PlateRecognizer:
    def __init__(self, model_path=None):
        self.device = torch.device(Config.DEVICE)
        self.model = CRNN().to(self.device)
        
        # Загружаем веса
        if model_path is None:
            model_path = os.path.join(Config.SAVE_DIR, Config.MODEL_NAME)
        
        if os.path.exists(model_path):
            checkpoint = torch.load(model_path, map_location=self.device)
            self.model.load_state_dict(checkpoint['model_state_dict'])
            print(f"Model loaded from {model_path}")
        else:
            print(f"Warning: Model not found at {model_path}. Using untrained model.")
        
        self.model.eval()
        
        # Трансформации
        self.transform = transforms.Compose([
            transforms.Resize((Config.IMG_HEIGHT, Config.IMG_WIDTH)),
            transforms.ToTensor(),
            transforms.Normalize(mean=[0.5], std=[0.5])
        ])
    
    def recognize_from_image(self, image):
        """Распознает номер с изображения"""

        # Загружаем изображение
        if isinstance(image, str):
            image = Image.open(image)
        image = image.convert('L')
        
        # Применяем трансформации
        image_tensor = self.transform(image).unsqueeze(0).to(self.device)
        
        # Предсказание
        with torch.no_grad():
            outputs = self.model(image_tensor)
            pred_texts = decode_predictions(outputs)
        
        return pred_texts[0] if pred_texts else ""
    
    def recognize_from_json(self, json_path):
        """Распознает номер из JSON аннотации"""
        # Получаем путь к изображению
        img_dir = os.path.join(os.path.dirname(os.path.dirname(json_path)), "img")
        img_name = os.path.basename(json_path).replace('.json', '.png')
        img_path = os.path.join(img_dir, img_name)
        
        if not os.path.exists(img_path):
            return f"Image not found: {img_path}"
        
        # Распознаем
        predicted_text = self.recognize_from_image(img_path)
        
        # Загружаем истинный текст из JSON
        with open(json_path, 'r', encoding='utf-8') as f:
            ann = json.load(f)
        true_text = ann.get('description', '')
        
        return {
            'predicted': predicted_text,
            'true': true_text,
            'correct': predicted_text == true_text
        }