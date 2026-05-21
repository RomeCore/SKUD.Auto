from PIL import Image
import torch
import numpy as np
from typing import Union, List, Dict, Tuple

from detect.inference import PlateDetector
from ocr.inference import PlateRecognizer


class ANPR:
    def __init__(self, detector_model_path: str = "models/best.pt", recognizer_model_path: str = None):
        """
        Инициализация системы ANPR (Automatic Number Plate Recognition)
        
        Args:
            detector_model_path: Путь к модели YOLO для детекции номеров
            recognizer_model_path: Путь к модели CRNN для распознавания текста
        """
        self.detector = PlateDetector(detector_model_path)
        self.recognizer = PlateRecognizer(recognizer_model_path)
    
    def recognize(self, image: Union[str, Image.Image, np.ndarray]) -> List[Dict]:
        """
        Основной метод для распознавания автомобильных номеров на изображении
        
        Args:
            image: Путь к изображению, объект PIL.Image или numpy array
            
        Returns:
            Список словарей с результатами распознавания для каждого найденного номера
        """
        # Загружаем изображение если передан путь
        if isinstance(image, str):
            pil_image = Image.open(image)
        elif isinstance(image, Image.Image):
            pil_image = image
        elif isinstance(image, np.ndarray):
            pil_image = Image.fromarray(image)
        else:
            raise ValueError(f"Неподдерживаемый тип изображения: {type(image)}")
        
        # Детекция номерных знаков
        detection_results = self.detector.detect(pil_image)
        
        results = []
        
        # Обрабатываем каждый обнаруженный номерной знак
        for result in detection_results:
            if hasattr(result, 'boxes') and result.boxes is not None:
                boxes = result.boxes
                
                for i in range(len(boxes)):
                    # Получаем координаты bounding box
                    box = boxes[i]
                    x1, y1, x2, y2 = box.xyxy[0].cpu().numpy()
                    
                    # Вырезаем область с номерным знаком
                    plate_region = pil_image.crop((x1, y1, x2, y2))
                    
                    # Распознаем текст на номерном знаке
                    plate_text = self.recognizer.recognize_from_image(plate_region)
                    
                    # Добавляем результат
                    result_dict = {
                        'bbox': {
                            'x1': float(x1),
                            'y1': float(y1),
                            'x2': float(x2),
                            'y2': float(y2)
                        },
                        'confidence': float(box.conf[0]) if box.conf is not None else 0.0,
                        'plate_text': plate_text,
                        'plate_image': plate_region
                    }
                    
                    results.append(result_dict)
        
        return results
    
    def recognize_batch(self, images: List[Union[str, Image.Image, np.ndarray]]) -> List[List[Dict]]:
        """
        Распознавание номеров на нескольких изображениях
        
        Args:
            images: Список изображений
            
        Returns:
            Список результатов для каждого изображения
        """
        all_results = []
        
        for image in images:
            results = self.recognize(image)
            all_results.append(results)
        
        return all_results
    
    def visualize_results(self, image: Union[str, Image.Image, np.ndarray], 
                         results: List[Dict], save_path: str = None) -> Image.Image:
        """
        Визуализация результатов распознавания на изображении
        
        Args:
            image: Исходное изображение
            results: Результаты распознавания
            save_path: Путь для сохранения результата (опционально)
            
        Returns:
            Изображение с визуализацией
        """
        from PIL import ImageDraw, ImageFont
        
        # Загружаем изображение если передан путь
        if isinstance(image, str):
            pil_image = Image.open(image)
        elif isinstance(image, Image.Image):
            pil_image = image.copy()
        elif isinstance(image, np.ndarray):
            pil_image = Image.fromarray(image)
        else:
            raise ValueError(f"Неподдерживаемый тип изображения: {type(image)}")
        
        draw = ImageDraw.Draw(pil_image)
        
        # Пытаемся загрузить шрифт, если не получится - используем стандартный
        try:
            font = ImageFont.truetype("arial.ttf", 20)
        except:
            font = ImageFont.load_default()
        
        for i, result in enumerate(results):
            bbox = result['bbox']
            text = result['plate_text']
            confidence = result['confidence']
            
            # Рисуем bounding box
            draw.rectangle(
                [(bbox['x1'], bbox['y1']), (bbox['x2'], bbox['y2'])],
                outline="green",
                width=3
            )
            
            # Добавляем текст с номером и уверенностью
            label = f"{text} ({confidence:.2f})"
            text_bbox = draw.textbbox((bbox['x1'], bbox['y1'] - 25), label, font=font)
            draw.rectangle(text_bbox, fill="green")
            draw.text((bbox['x1'], bbox['y1'] - 25), label, fill="white", font=font)
        
        # Сохраняем если указан путь
        if save_path:
            pil_image.save(save_path)
            print(f"Результат сохранен в: {save_path}")
        
        return pil_image
    
    def save_results(self, results: List[Dict], output_path: str = "results.json"):
        """
        Сохранение результатов в JSON файл
        
        Args:
            results: Результаты распознавания
            output_path: Путь для сохранения JSON файла
        """
        import json
        
        # Конвертируем PIL изображения в base64 для сохранения
        serializable_results = []
        for result in results:
            serializable_result = result.copy()
            
            # Конвертируем PIL Image в base64
            if 'plate_image' in serializable_result:
                import io
                import base64
                
                img_byte_arr = io.BytesIO()
                serializable_result['plate_image'].save(img_byte_arr, format='PNG')
                img_byte_arr = img_byte_arr.getvalue()
                serializable_result['plate_image_base64'] = base64.b64encode(img_byte_arr).decode('utf-8')
                del serializable_result['plate_image']
            
            serializable_results.append(serializable_result)
        
        with open(output_path, 'w', encoding='utf-8') as f:
            json.dump(serializable_results, f, ensure_ascii=False, indent=2)
        
        print(f"Результаты сохранены в: {output_path}")


def main():
    """
    Пример использования системы ANPR
    """
    import argparse
    import os
    
    parser = argparse.ArgumentParser(description='ANPR - Automatic Number Plate Recognition')
    parser.add_argument('--image', type=str, help='Путь к изображению для распознавания')
    parser.add_argument('--folder', type=str, help='Папка с изображениями для пакетной обработки')
    parser.add_argument('--detector', type=str, default='models/best.pt', 
                       help='Путь к модели детектора (по умолчанию: models/best.pt)')
    parser.add_argument('--recognizer', type=str, default=None,
                       help='Путь к модели распознавателя (по умолчанию: из конфига)')
    parser.add_argument('--output', type=str, default='output',
                       help='Папка для сохранения результатов (по умолчанию: output)')
    parser.add_argument('--visualize', action='store_true',
                       help='Визуализировать результаты на изображении')
    
    args = parser.parse_args()
    
    # Создаем папку для результатов если её нет
    os.makedirs(args.output, exist_ok=True)
    
    # Инициализируем систему ANPR
    print("Инициализация системы ANPR...")
    anpr = ANPR(
        detector_model_path=args.detector,
        recognizer_model_path=args.recognizer
    )
    print("Система ANPR готова к работе!")
    
    # Обработка одного изображения
    if args.image:
        print(f"\nОбработка изображения: {args.image}")
        
        # Распознавание
        results = anpr.recognize(args.image)
        
        # Вывод результатов
        print(f"\nНайдено номерных знаков: {len(results)}")
        for i, result in enumerate(results):
            print(f"\nНомерной знак #{i+1}:")
            print(f"  Текст: {result['plate_text']}")
            print(f"  Уверенность детекции: {result['confidence']:.2f}")
            print(f"  Координаты: ({result['bbox']['x1']:.0f}, {result['bbox']['y1']:.0f}) - "
                  f"({result['bbox']['x2']:.0f}, {result['bbox']['y2']:.0f})")
        
        # Визуализация
        if args.visualize:
            output_image_path = os.path.join(args.output, 
                                           f"result_{os.path.basename(args.image)}")
            anpr.visualize_results(args.image, results, output_image_path)
        
        # Сохранение результатов
        output_json_path = os.path.join(args.output, 
                                      f"results_{os.path.splitext(os.path.basename(args.image))[0]}.json")
        anpr.save_results(results, output_json_path)
    
    # Пакетная обработка папки
    elif args.folder:
        print(f"\nПакетная обработка папки: {args.folder}")
        
        # Получаем список изображений
        image_extensions = ['.jpg', '.jpeg', '.png', '.bmp', '.tiff']
        image_files = []
        for ext in image_extensions:
            image_files.extend([f for f in os.listdir(args.folder) 
                              if f.lower().endswith(ext)])
        
        print(f"Найдено изображений: {len(image_files)}")
        
        all_results = []
        for i, image_file in enumerate(image_files):
            print(f"\nОбработка {i+1}/{len(image_files)}: {image_file}")
            
            image_path = os.path.join(args.folder, image_file)
            results = anpr.recognize(image_path)
            
            print(f"  Найдено номерных знаков: {len(results)}")
            
            # Визуализация
            if args.visualize and results:
                output_image_path = os.path.join(args.output, 
                                               f"result_{image_file}")
                anpr.visualize_results(image_path, results, output_image_path)
            
            # Сохраняем результаты для этого изображения
            if results:
                serializable_results = []
                for r in results:
                    sr = r.copy()
                    if 'plate_image' in sr:
                        del sr['plate_image']
                    serializable_results.append(sr)
                image_results = {
                    'image_file': image_file,
                    'plates': serializable_results
                }
                all_results.append(image_results)
        
        # Сохраняем все результаты
        if all_results:
            output_json_path = os.path.join(args.output, "batch_results.json")
            import json
            with open(output_json_path, 'w', encoding='utf-8') as f:
                json.dump(all_results, f, ensure_ascii=False, indent=2)
            print(f"\nВсе результаты сохранены в: {output_json_path}")
    
    else:
        print("\nИспользование:")
        print("  Для обработки одного изображения: python anpr.py --image путь/к/изображению.jpg")
        print("  Для пакетной обработки папки: python anpr.py --folder путь/к/папке")
        print("  Для визуализации добавьте флаг --visualize")
        print("\nПримеры:")
        print("  python anpr.py --image test.jpg --visualize")
        print("  python anpr.py --folder images/ --output results/ --visualize")


if __name__ == "__main__":
    main()
