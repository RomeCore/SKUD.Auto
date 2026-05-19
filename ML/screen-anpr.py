import mss
import mss.tools
import cv2
import os
import numpy as np
from PIL import Image
import time
from datetime import datetime

from anpr import ANPR

class ScreenANPR(ANPR):
    """Расширение ANPR для захвата экрана в реальном времени"""
    
    def __init__(self, detector_model_path="models/best.pt", recognizer_model_path=None):
        super().__init__(detector_model_path, recognizer_model_path)
        self.sct = mss.mss()
        self.fps = 0
        self.frame_count = 0
        self.last_time = time.time()
    
    def capture_screen(self, monitor_number=1, region=None):
        """
        Захватывает текущий экран
        
        Args:
            monitor_number: Номер монитора (1 - основной)
            region: Область захвата (left, top, width, height)
        
        Returns:
            PIL Image
        """
        if region:
            monitor = {
                "left": region[0],
                "top": region[1],
                "width": region[2],
                "height": region[3]
            }
        else:
            monitor = self.sct.monitors[monitor_number]
        
        # Захватываем экран
        screenshot = self.sct.grab(monitor)
        
        # Конвертируем в PIL Image
        img = Image.frombytes("RGB", screenshot.size, screenshot.rgb)
        
        return img
    
    def real_time_recognition(self, region=None, interval=0.1, show_fps=True, 
                              save_frames=False, output_dir="screen_captures"):
        """
        Распознавание номеров в реальном времени с экрана
        
        Args:
            region: Область захвата (left, top, width, height)
            interval: Интервал между кадрами (секунды)
            show_fps: Показывать FPS
            save_frames: Сохранять ли кадры с номерами
            output_dir: Папка для сохранения
        """
        print("Запуск распознавания экрана в реальном времени...")
        print("Нажмите Ctrl+C для остановки")
        
        if save_frames:
            os.makedirs(output_dir, exist_ok=True)
        
        try:
            while True:
                # Захват экрана
                frame_start = time.time()
                screen = self.capture_screen(region=region)
                
                # Распознавание номеров
                results = self.recognize(screen)
                
                # Визуализация результатов
                frame = self.visualize_results(screen, results)
                
                # Конвертируем в формат для отображения
                frame_cv = cv2.cvtColor(np.array(frame), cv2.COLOR_RGB2BGR)
                
                # Расчет FPS
                self.frame_count += 1
                if self.frame_count % 10 == 0:
                    current_time = time.time()
                    self.fps = 10 / (current_time - self.last_time)
                    self.last_time = current_time
                
                # Добавляем информацию на кадр
                if show_fps:
                    cv2.putText(frame_cv, f"FPS: {self.fps:.1f}", (10, 30),
                               cv2.FONT_HERSHEY_SIMPLEX, 1, (0, 255, 0), 2)
                    cv2.putText(frame_cv, f"Номеров: {len(results)}", (10, 70),
                               cv2.FONT_HERSHEY_SIMPLEX, 1, (0, 255, 0), 2)
                
                # Сохраняем кадры с номерами
                if save_frames and results:
                    timestamp = datetime.now().strftime("%Y%m%d_%H%M%S_%f")
                    for i, result in enumerate(results):
                        if result['plate_image']:
                            plate_path = os.path.join(output_dir, 
                                                      f"plate_{timestamp}_{i}.png")
                            result['plate_image'].save(plate_path)
                
                # Отображаем результат
                cv2.imshow("ANPR - Захват экрана (нажмите ESC для выхода)", frame_cv)
                
                # Выход по ESC
                if cv2.waitKey(1) & 0xFF == 27:
                    break
                
                # Контроль интервала
                elapsed = time.time() - frame_start
                if elapsed < interval:
                    time.sleep(interval - elapsed)
                    
        except KeyboardInterrupt:
            print("\nОстановка захвата экрана")
        finally:
            cv2.destroyAllWindows()
    
    def capture_and_save(self, output_file="screenshot.png", region=None):
        """Просто сохраняет скриншот экрана"""
        screen = self.capture_screen(region=region)
        screen.save(output_file)
        print(f"Скриншот сохранен в: {output_file}")
        return screen

    def batch_screenshots(self, count=10, interval=1, region=None, 
                          output_dir="screenshots"):
        """
        Делает серию скриншотов
        
        Args:
            count: Количество скриншотов
            interval: Интервал между скриншотами (секунды)
        """
        os.makedirs(output_dir, exist_ok=True)
        
        for i in range(count):
            timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
            filename = os.path.join(output_dir, f"screenshot_{timestamp}.png")
            
            screen = self.capture_screen(region=region)
            screen.save(filename)
            
            print(f"Скриншот {i+1}/{count} сохранен: {filename}")
            
            if i < count - 1:
                time.sleep(interval)

def main():
    anpr = ScreenANPR()
    anpr.real_time_recognition()

if __name__ == "__main__":
    main()