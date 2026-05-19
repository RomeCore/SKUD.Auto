import os
import torch
import torch.nn as nn
import torch.optim as optim
from torch.utils.data import DataLoader
import torchvision.transforms as transforms
from tqdm import tqdm
import warnings
warnings.filterwarnings('ignore')

from ocr.config import Config
from ocr.dataset import PlateDataset
from ocr.model import CRNN


class CTCLoss(nn.Module):
    """Обертка для CTC loss с обработкой разных длин"""
    def __init__(self):
        super(CTCLoss, self).__init__()
        self.ctc_loss = nn.CTCLoss(blank=0, zero_infinity=True)
    
    def forward(self, log_probs, targets, input_lengths, target_lengths):
        # log_probs: [batch_size, seq_len, num_classes]
        log_probs = log_probs.log_softmax(2)
        log_probs = log_probs.permute(1, 0, 2)  # [seq_len, batch_size, num_classes] для CTC
        
        return self.ctc_loss(log_probs, targets, input_lengths, target_lengths)


def train_epoch(model, dataloader, criterion, optimizer, device):
    """Одна эпоха обучения"""
    model.train()
    total_loss = 0
    
    pbar = tqdm(dataloader, desc="Training")
    for batch_idx, (images, targets, target_lengths, texts) in enumerate(pbar):
        images = images.to(device)
        targets = targets.to(device)
        target_lengths = target_lengths.to(device)
        
        # Длины входных последовательностей (после CNN)
        batch_size = images.size(0)
        input_lengths = torch.full(
            size=(batch_size,), 
            fill_value=model(images).size(1), 
            dtype=torch.long
        ).to(device)
        
        # Forward pass
        outputs = model(images)
        loss = criterion(outputs, targets, input_lengths, target_lengths)
        
        # Backward pass
        optimizer.zero_grad()
        loss.backward()
        optimizer.step()
        
        total_loss += loss.item()
        
        # Обновляем progress bar
        pbar.set_postfix({'loss': loss.item()})
    
    return total_loss / len(dataloader)


def validate(model, dataloader, criterion, device):
    """Валидация"""
    model.eval()
    total_loss = 0
    correct = 0
    total = 0
    
    with torch.no_grad():
        pbar = tqdm(dataloader, desc="Validation")
        for images, targets, target_lengths, texts in pbar:
            images = images.to(device)
            targets = targets.to(device)
            target_lengths = target_lengths.to(device)
            
            # Длины входных последовательностей
            batch_size = images.size(0)
            input_lengths = torch.full(
                size=(batch_size,), 
                fill_value=model(images).size(1), 
                dtype=torch.long
            ).to(device)
            
            # Forward pass
            outputs = model(images)
            loss = criterion(outputs, targets, input_lengths, target_lengths)
            
            total_loss += loss.item()
            
            # Декодируем предсказания
            preds = decode_predictions(outputs)
            
            # Считаем точность
            for pred, true in zip(preds, texts):
                if pred == true:
                    correct += 1
                total += 1
            
            pbar.set_postfix({'loss': loss.item(), 'acc': correct/max(total, 1)})
    
    accuracy = correct / max(total, 1)
    return total_loss / len(dataloader), accuracy


def decode_predictions(outputs):
    """Декодирует выходы модели в текст"""
    # outputs: [batch, seq_len, num_classes]
    _, preds = torch.max(outputs, 2)  # [batch, seq_len]
    
    decoded_texts = []
    for pred in preds:
        # Удаляем повторяющиеся символы и blank символы (0)
        decoded = []
        prev_char = -1
        for char_idx in pred:
            if char_idx != prev_char and char_idx != 0:
                decoded.append(Config.CHARS[char_idx - 1])  # -1 т.к. 0 это blank
            prev_char = char_idx
        
        decoded_texts.append(''.join(decoded))
    
    return decoded_texts


def main(preloaded_path = None):
    # Создаем директорию для сохранения моделей
    os.makedirs(Config.SAVE_DIR, exist_ok=True)
    
    # Трансформации для изображений
    transform = transforms.Compose([
        transforms.Resize((Config.IMG_HEIGHT, Config.IMG_WIDTH)),
        transforms.ToTensor(),
        transforms.Normalize(mean=[0.5], std=[0.5])
    ])
    
    # Загружаем данные
    print("Loading datasets...")
    train_dataset = PlateDataset(Config.TRAIN_DIR, transform=transform)
    test_dataset = PlateDataset(Config.TEST_DIR, transform=transform)
    
    train_loader = DataLoader(
        train_dataset,
        batch_size=Config.BATCH_SIZE,
        shuffle=True,
        num_workers=Config.NUM_WORKERS,
        collate_fn=PlateDataset.collate_fn
    )
    
    test_loader = DataLoader(
        test_dataset,
        batch_size=Config.BATCH_SIZE,
        shuffle=False,
        num_workers=Config.NUM_WORKERS,
        collate_fn=PlateDataset.collate_fn
    )
    
    print(f"Train samples: {len(train_dataset)}")
    print(f"Test samples: {len(test_dataset)}")
    
    # Инициализируем модель
    device = torch.device(Config.DEVICE)
    model = CRNN().to(device)

    # Функция потерь и оптимизатор
    criterion = CTCLoss()
    optimizer = optim.Adam(model.parameters(), lr=Config.LEARNING_RATE)
    
    # Scheduler для уменьшения learning rate
    scheduler = optim.lr_scheduler.ReduceLROnPlateau(
        optimizer, mode='min', factor=0.5, patience=5, verbose=True
    )
    
    if isinstance(preloaded_path, str):
        checkpoint = torch.load(preloaded_path, map_location=device)
        model.load_state_dict(checkpoint['model_state_dict'])
        print(f"Loaded model state from '{preloaded_path}'")
    
    # Обучение
    print(f"Starting training on {device}...")
    best_accuracy = 0
    
    for epoch in range(Config.EPOCHS):
        print(f"\nEpoch {epoch + 1}/{Config.EPOCHS}")
        
        # Обучение
        train_loss = train_epoch(model, train_loader, criterion, optimizer, device)
        
        # Валидация
        val_loss, val_accuracy = validate(model, test_loader, criterion, device)
        
        # Обновляем scheduler
        scheduler.step(val_loss)
        
        print(f"Train Loss: {train_loss:.4f}, Val Loss: {val_loss:.4f}, Val Accuracy: {val_accuracy:.4f}")
        
        # Сохраняем лучшую модель
        if val_accuracy > best_accuracy:
            best_accuracy = val_accuracy
            torch.save({
                'epoch': epoch,
                'model_state_dict': model.state_dict(),
                'optimizer_state_dict': optimizer.state_dict(),
                'val_accuracy': val_accuracy,
                'val_loss': val_loss,
            }, os.path.join(Config.SAVE_DIR, Config.MODEL_NAME))
            print(f"Model saved with accuracy: {val_accuracy:.4f}")
    
    print(f"\nTraining completed! Best accuracy: {best_accuracy:.4f}")


if __name__ == "__main__":
    main()