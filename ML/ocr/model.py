import torch
import torch.nn as nn
import torch.nn.functional as F
from ocr.config import Config


class CRNN(nn.Module):
    """CRNN модель для распознавания текста"""
    
    def __init__(self):
        super(CRNN, self).__init__()
        
        # CNN часть
        self.cnn = nn.Sequential(
            # Block 1
            nn.Conv2d(Config.CHANNELS, 64, kernel_size=3, stride=1, padding=1),
            nn.BatchNorm2d(64),
            nn.ReLU(inplace=True),
            nn.MaxPool2d(kernel_size=2, stride=2),
            
            # Block 2
            nn.Conv2d(64, 128, kernel_size=3, stride=1, padding=1),
            nn.BatchNorm2d(128),
            nn.ReLU(inplace=True),
            nn.MaxPool2d(kernel_size=2, stride=2),
            
            # Block 3
            nn.Conv2d(128, 256, kernel_size=3, stride=1, padding=1),
            nn.BatchNorm2d(256),
            nn.ReLU(inplace=True),
            
            # Block 4
            nn.Conv2d(256, 256, kernel_size=3, stride=1, padding=1),
            nn.BatchNorm2d(256),
            nn.ReLU(inplace=True),
            nn.MaxPool2d(kernel_size=(2, 1), stride=(2, 1)),
            
            # Block 5
            nn.Conv2d(256, 512, kernel_size=3, stride=1, padding=1),
            nn.BatchNorm2d(512),
            nn.ReLU(inplace=True),
            
            # Block 6
            nn.Conv2d(512, 512, kernel_size=3, stride=1, padding=1),
            nn.BatchNorm2d(512),
            nn.ReLU(inplace=True),
            nn.MaxPool2d(kernel_size=(2, 1), stride=(2, 1)),
            
            # Block 7
            nn.Conv2d(512, 512, kernel_size=2, stride=1, padding=0),
            nn.BatchNorm2d(512),
            nn.ReLU(inplace=True)
        )
        
        # RNN часть (BiLSTM)
        self.rnn = nn.LSTM(
            input_size=512,
            hidden_size=256,
            num_layers=2,
            bidirectional=True,
            batch_first=True
        )
        
        # Fully connected слой
        self.fc = nn.Linear(256 * 2, Config.NUM_CLASSES)
    
    def forward(self, x):
        # CNN forward
        x = self.cnn(x)
        
        # Подготовка для RNN: [batch, channels, height, width] -> [batch, width, channels * height]
        batch_size = x.size(0)
        x = x.squeeze(2)  # Убираем высоту (она стала 1)
        x = x.permute(0, 2, 1)  # [batch, width, channels]
        
        # RNN forward
        x, _ = self.rnn(x)
        
        # Fully connected
        x = self.fc(x)
        
        return x  # [batch, sequence_length, num_classes]