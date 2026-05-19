import os
import json
import torch
from torch.utils.data import Dataset
from PIL import Image
import torchvision.transforms as transforms

from ocr.config import Config

class PlateDataset(Dataset):
    def __init__(self, data_dir, transform=None):
        self.cache = dict()
        self.data_dir = data_dir
        self.transform = transform
        self.img_dir = os.path.join(data_dir, "img")
        self.ann_dir = os.path.join(data_dir, "ann")
        
        # Получаем список всех json файлов
        self.annotations = []
        for ann_file in os.listdir(self.ann_dir):
            if ann_file.endswith('.json'):
                img_name = ann_file.replace('.json', '.png')
                img_path = os.path.join(self.img_dir, img_name)
                ann_path = os.path.join(self.ann_dir, ann_file)
                
                if os.path.exists(img_path):
                    self.annotations.append((img_path, ann_path))
    
    def __len__(self):
        return len(self.annotations)
    
    def __getitem__(self, idx):
        if idx in self.cache:
            return self.cache[idx]

        img_path, ann_path = self.annotations[idx]
        
        # Загружаем изображение
        image = Image.open(img_path).convert('L')  # Конвертируем в grayscale
        
        # Загружаем аннотацию
        with open(ann_path, 'r', encoding='utf-8') as f:
            ann = json.load(f)
        
        # Получаем текст номера
        text = ann.get('description', '')
        
        # Преобразуем текст в индексы
        target = self.text_to_indices(text)
        
        # Применяем трансформации
        if self.transform:
            image = self.transform(image)
        else:
            # Стандартные трансформации
            transform = transforms.Compose([
                transforms.Resize((Config.IMG_HEIGHT, Config.IMG_WIDTH)),
                transforms.ToTensor(),
                transforms.Normalize(mean=[0.5], std=[0.5])
            ])
            image = transform(image)
        
        target = torch.tensor(target, dtype=torch.long)
        self.cache[idx] = (image, target, text)
        return image, target, text
    
    def text_to_indices(self, text):
        """Преобразует текст в индексы символов"""
        indices = []
        for char in text:
            if char in Config.CHARS:
                indices.append(Config.CHARS.index(char) + 1)  # +1 т.к. 0 зарезервирован для CTC blank
        return indices
    
    @staticmethod
    def collate_fn(batch):
        """Функция для батчирования данных разной длины"""
        images = []
        targets = []
        texts = []
        
        for image, target, text in batch:
            images.append(image)
            targets.append(target)
            texts.append(text)
        
        # Собираем изображения в батч
        images = torch.stack(images, 0)
        
        # Для CTC нужны длины таргетов
        target_lengths = torch.tensor([len(t) for t in targets], dtype=torch.long)
        
        # Объединяем все таргеты в один тензор
        targets = torch.cat(targets, 0)
        
        return images, targets, target_lengths, texts