# SKUD.Auto - Система контроля доступа для автотранспорта

## 🚀 Быстрый старт

### Вариант 1: Автоматический запуск (рекомендуется)
```bash
start-project.bat
```

### Вариант 2: Ручной запуск

#### 1. Запуск базы данных (PostgreSQL + pgAdmin)
```bash
docker-compose up -d
```

#### 2. Применение миграций
```bash
cd "SKUD.Auto\SKUD.Auto"
dotnet ef database update
```

#### 3. Запуск приложения
```bash
cd "SKUD.Auto\SKUD.Auto"
dotnet run
```

## 🌐 Доступ к сервисам

- **Веб-приложение**: https://localhost:5001
- **Тест базы данных**: https://localhost:5001/database-test
- **PostgreSQL**: localhost:5432
- **pgAdmin**: http://localhost:5050

### Данные для pgAdmin:
- **Email**: admin@skud.local
- **Пароль**: admin_password_123

### Данные для подключения к базе:
- **База данных**: skud_auto_db
- **Пользователь**: skud_user
- **Пароль**: skud_password_123

## 📁 Структура проекта

### Модели данных (`Data/Models/`)
- `Owner.cs` - Владельцы транспортных средств
- `Vehicle.cs` - Транспортные средства
- `Checkpoint.cs` - Контрольно-пропускные пункты
- `Camera.cs` - Камеры наблюдения
- `AccessRule.cs` - Правила доступа
- `JournalEntry.cs` - Записи журнала проездов

### Сервисы (`Services/`)
- `OwnerService.cs` - Управление владельцами
- `VehicleService.cs` - Управление транспортными средствами
- `CheckpointService.cs` - Управление КПП
- `CameraService.cs` - Управление камерами
- `AccessRuleService.cs` - Управление правилами доступа
- `JournalService.cs` - Управление журналом

### Компоненты (`Components/`)
- `Pages/DatabaseTest.razor` - Тестовая страница для проверки БД
- `Pages/Home.razor` - Главная страница
- `App.razor` - Корневой компонент

## 🗄️ Структура базы данных

### Основные таблицы:
1. **Owners** - Владельцы
2. **Vehicles** - Транспортные средства
3. **Checkpoints** - КПП
4. **Cameras** - Камеры
5. **AccessRules** - Правила доступа
6. **JournalEntries** - Журнал проездов

### Связи:
- Владелец → Транспортные средства (1 ко многим)
- Транспортное средство → Правила доступа (1 ко многим)
- КПП → Камеры (1 ко многим)
- КПП → Правила доступа (1 ко многим)
- КПП → Записи журнала (1 ко многим)

## 🔧 Технологии

- **Backend**: ASP.NET Core 8.0, C#
- **Frontend**: Blazor (Server + WebAssembly)
- **Database**: PostgreSQL 15
- **ORM**: Entity Framework Core 8
- **Containerization**: Docker, Docker Compose
- **Admin**: pgAdmin 4

## 📊 Проверка работы

После запуска откройте в браузере:
1. https://localhost:5001/database-test - для проверки подключения к БД
2. Нажмите "Создать тестовые данные" для заполнения базы

## 🐛 Отладка

### Просмотр логов Docker:
```bash
docker-compose logs -f
```

### Остановка контейнеров:
```bash
docker-compose down
```

### Пересоздание базы данных:
```bash
docker-compose down -v
docker-compose up -d
dotnet ef database update
```

## 📝 Следующие шаги

1. ✅ Создание моделей данных
2. ✅ Настройка Entity Framework Core
3. ✅ Создание миграций
4. ✅ Настройка Docker с PostgreSQL
5. ✅ Создание сервисов
6. ⏳ Создание UI компонентов
7. ⏳ Реализация системы распознавания
8. ⏳ Добавление аутентификации
9. ⏳ Настройка SignalR для реального времени

## 🔗 Полезные ссылки

- [Entity Framework Core документация](https://docs.microsoft.com/ef/core/)
- [Blazor документация](https://docs.microsoft.com/aspnet/core/blazor/)
- [PostgreSQL документация](https://www.postgresql.org/docs/)
- [Docker документация](https://docs.docker.com/)