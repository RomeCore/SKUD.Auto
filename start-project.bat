@echo off
echo ========================================
echo Запуск SKUD.Auto проекта
echo ========================================

REM Запуск Docker контейнеров
echo 1. Запуск PostgreSQL и pgAdmin...
docker-compose up -d

REM Ожидание запуска PostgreSQL
echo 2. Ожидание запуска базы данных...
timeout /t 10 /nobreak > nul

REM Применение миграций
echo 3. Применение миграций базы данных...
cd "SKUD.Auto\SKUD.Auto"
dotnet ef database update
cd ..\..

REM Запуск проекта
echo 4. Запуск веб-приложения...
echo.
echo Приложение будет доступно по адресу:
echo - Веб-приложение: https://localhost:5001
echo - База данных: localhost:5432
echo - pgAdmin: http://localhost:5050
echo.
echo Данные для входа в pgAdmin:
echo - Email: admin@skud.local
echo - Пароль: admin_password_123
echo.
echo Нажмите Ctrl+C для остановки приложения
echo ========================================

cd "SKUD.Auto\SKUD.Auto"
dotnet run