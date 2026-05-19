import torch

class Config:
    # Пути к данным
    DATA_ROOT = "dataset/plates-v1"
    TRAIN_DIR = f"{DATA_ROOT}/train"
    TEST_DIR = f"{DATA_ROOT}/val"
    
    # Параметры модели
    IMG_HEIGHT = 32
    IMG_WIDTH = 128
    CHANNELS = 1  # grayscale
    
    # Символы для распознавания
    CHARS = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"
    NUM_CLASSES = len(CHARS) + 1  # +1 для CTC blank символа
    
    # Параметры обучения
    BATCH_SIZE = 64
    NUM_WORKERS = 4
    LEARNING_RATE = 0.0002
    EPOCHS = 50
    DEVICE = "cuda" if torch.cuda.is_available() else "cpu"
    
    # Сохранение модели
    SAVE_DIR = "checkpoints"
    MODEL_NAME = "plate_ocr_model.pth"