import os
import sys
import argparse
from pathlib import Path

# Добавляем путь к src для импорта модулей
sys.path.append(str(Path(__file__).parent))

from ocr.train import main as train_main
from ocr.inference import PlateRecognizer
from ocr.config import Config


def train_model(preloaded_path = None):
    """Запуск тренировки модели"""
    print("=" * 60)
    print("НАЧАЛО ТРЕНИРОВКИ OCR МОДЕЛИ ДЛЯ АВТОМОБИЛЬНЫХ НОМЕРОВ")
    print("=" * 60)
    
    # Проверяем наличие данных
    if not os.path.exists(Config.DATA_ROOT):
        print(f"ОШИБКА: Директория с данными не найдена: {Config.DATA_ROOT}")
        print("Пожалуйста, убедитесь что датасет находится в правильной директории.")
        return
    
    train_dir = os.path.join(Config.TRAIN_DIR, "ann")
    test_dir = os.path.join(Config.TEST_DIR, "ann")
    
    if not os.path.exists(train_dir):
        print(f"ОШИБКА: Тренировочные данные не найдены: {train_dir}")
        return
    
    if not os.path.exists(test_dir):
        print(f"ОШИБКА: Тестовые данные не найдены: {test_dir}")
        return
    
    # Считаем количество файлов
    train_files = [f for f in os.listdir(train_dir) if f.endswith('.json')]
    test_files = [f for f in os.listdir(test_dir) if f.endswith('.json')]
    
    print(f"Найдено тренировочных примеров: {len(train_files)}")
    print(f"Найдено тестовых примеров: {len(test_files)}")
    
    if len(train_files) == 0 or len(test_files) == 0:
        print("ОШИБКА: Недостаточно данных для тренировки")
        return
    
    print("\nПараметры тренировки:")
    print(f"  Размер изображения: {Config.IMG_WIDTH}x{Config.IMG_HEIGHT}")
    print(f"  Размер батча: {Config.BATCH_SIZE}")
    print(f"  Learning rate: {Config.LEARNING_RATE}")
    print(f"  Количество эпох: {Config.EPOCHS}")
    print(f"  Устройство: {Config.DEVICE}")
    print(f"  Символы для распознавания: {Config.CHARS}")
    print(f"  Всего классов: {Config.NUM_CLASSES}")
    
    print("\n" + "=" * 60)
    
    # Запускаем тренировку
    train_main(preloaded_path)


def test_model():
    """Тестирование обученной модели"""
    print("=" * 60)
    print("ТЕСТИРОВАНИЕ ОБУЧЕННОЙ МОДЕЛИ")
    print("=" * 60)
    
    model_path = os.path.join(Config.SAVE_DIR, Config.MODEL_NAME)
    
    if not os.path.exists(model_path):
        print(f"ОШИБКА: Обученная модель не найдена: {model_path}")
        print("Сначала запустите тренировку: python main.py --train")
        return
    
    # Инициализируем распознаватель
    recognizer = PlateRecognizer(model_path)
    
    # Тестируем на нескольких примерах из тестовой выборки
    test_ann_dir = os.path.join(Config.TEST_DIR, "ann")
    test_files = [f for f in os.listdir(test_ann_dir) if f.endswith('.json')]
    
    if not test_files:
        print("Тестовые файлы не найдены")
        return
    
    print(f"\nТестируем на {min(5, len(test_files))} примерах из тестовой выборки:\n")
    
    correct = 0
    total = min(5, len(test_files))
    
    for i, json_file in enumerate(test_files[:total]):
        json_path = os.path.join(test_ann_dir, json_file)
        result = recognizer.recognize_from_json(json_path)
        
        if isinstance(result, dict):
            status = "✓" if result['correct'] else "✗"
            print(f"{i+1}. {json_file}")
            print(f"   Истинный номер: {result['true']}")
            print(f"   Предсказанный:  {result['predicted']}")
            print(f"   Статус: {status}")
            print()
            
            if result['correct']:
                correct += 1
        else:
            print(f"{i+1}. Ошибка: {result}")
    
    accuracy = correct / total * 100
    print(f"Точность на тестовых примерах: {accuracy:.1f}% ({correct}/{total})")
    
    # Демонстрация на одном примере с выводом изображения
    print("\n" + "=" * 60)
    print("ДЕМОНСТРАЦИЯ РАБОТЫ МОДЕЛИ:")
    print("=" * 60)
    
    if test_files:
        demo_file = test_files[0]
        demo_path = os.path.join(test_ann_dir, demo_file)
        result = recognizer.recognize_from_json(demo_path)
        
        if isinstance(result, dict):
            print(f"Файл: {demo_file}")
            print(f"Истинный номер: {result['true']}")
            print(f"Предсказанный номер: {result['predicted']}")
            
            # Показываем путь к изображению
            img_dir = os.path.join(Config.TEST_DIR, "img")
            img_path = os.path.join(img_dir, demo_file.replace('.json', '.png'))
            if os.path.exists(img_path):
                print(f"Изображение: {img_path}")
            else:
                print(f"Изображение не найдено: {img_path}")


def interactive_mode():
    """Интерактивный режим для распознавания произвольных изображений"""
    print("=" * 60)
    print("ИНТЕРАКТИВНЫЙ РЕЖИМ РАСПОЗНАВАНИЯ")
    print("=" * 60)
    
    model_path = os.path.join(Config.SAVE_DIR, Config.MODEL_NAME)
    
    if not os.path.exists(model_path):
        print(f"ОШИБКА: Обученная модель не найдена: {model_path}")
        print("Сначала запустите тренировку: python main.py --train")
        return
    
    recognizer = PlateRecognizer(model_path)
    
    while True:
        print("\nВведите путь к изображению автомобильного номера")
        print("(или 'exit' для выхода, 'demo' для демо-примера):")
        
        user_input = input("> ").strip()
        
        if user_input.lower() == 'exit':
            break
        elif user_input.lower() == 'demo':
            # Используем демо-пример из тестовой выборки
            test_ann_dir = os.path.join(Config.TEST_DIR, "ann")
            test_files = [f for f in os.listdir(test_ann_dir) if f.endswith('.json')]
            if test_files:
                demo_file = test_files[0]
                img_dir = os.path.join(Config.TEST_DIR, "img")
                img_path = os.path.join(img_dir, demo_file.replace('.json', '.png'))
                user_input = img_path
                print(f"Используется демо-файл: {img_path}")
            else:
                print("Демо-файлы не найдены")
                continue
        
        if not os.path.exists(user_input):
            print(f"ОШИБКА: Файл не найден: {user_input}")
            continue
        
        try:
            predicted = recognizer.recognize_from_image(user_input)
            print(f"\nРаспознанный номер: {predicted}")
            print(f"Изображение: {user_input}")
        except Exception as e:
            print(f"ОШИБКА при распознавании: {e}")


def main():
    parser = argparse.ArgumentParser(description='OCR для автомобильных номеров')
    parser.add_argument('--train', action='store_true', help='Запустить тренировку модели')
    parser.add_argument('--test', action='store_true', help='Протестировать обученную модель')
    parser.add_argument('--interactive', action='store_true', help='Интерактивный режим распознавания')
    parser.add_argument('--all', action='store_true', help='Запустить тренировку, затем тестирование')
    
    args = parser.parse_args()
    
    # Если не указаны аргументы, показываем справку
    if not any(vars(args).values()):
        parser.print_help()
        print("\nПримеры использования:")
        print("  python main.py --train          # Только тренировка")
        print("  python main.py --test           # Только тестирование")
        print("  python main.py --interactive    # Интерактивный режим")
        print("  python main.py --all            # Полный цикл (тренировка + тест)")
        return
    
    if args.all:
        train_model()
        if os.path.exists(os.path.join(Config.SAVE_DIR, Config.MODEL_NAME)):
            test_model()
    
    if args.train:
        train_model()
    
    if args.test:
        test_model()
    
    if args.interactive:
        interactive_mode()


if __name__ == "__main__":
    train_model("checkpoints/0.998 plate_ocr_model.pth")