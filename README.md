# Веб-сайт кинотеатра

Учебный проект для практики в колледже. Сайт кинотеатра с афишей, расписанием сеансов и покупкой билетов с выбором мест.

База данных: PostgreSQL, 13 таблиц.

Описание функций и схема базы данных: [functions-and-db.pdf](./functions-and-db.pdf)

## Подготовка к запуску

Скопируйте пример настроек в файл `.env`:

```bash
cp .env.example .env
```

Откройте `.env` и задайте собственный пароль в `POSTGRES_PASSWORD`.

## Запуск проекта

Сборка и запуск базы данных, API и React-клиента:

```bash
docker compose up -d --build
```

После запуска:

- сайт: http://localhost:5173
- API: http://localhost:8080
- Swagger: http://localhost:8080/swagger

## Настройки окружения

Основные параметры задаются в файле `.env`:

- `POSTGRES_DB` — имя базы данных PostgreSQL.
- `POSTGRES_USER` — пользователь PostgreSQL.
- `POSTGRES_PASSWORD` — пароль PostgreSQL.
- `VITE_API_URL` — адрес API, используемый React-клиентом.
- `CLIENT_ORIGIN` — адрес React-клиента, разрешённый в CORS API.

Если меняете `VITE_API_URL`, пересоберите клиент:

```bash
docker compose up -d --build client
```

Скрипты из `database/init/` (схема и начальные данные) выполняются автоматически при первом запуске, пока папка `database/data/` пуста.

## Остановка

```bash
docker compose down
```

Данные базы хранятся в `database/data/` и в git не попадают (см. `.gitignore`).

Чтобы полностью пересоздать базу с нуля, сначала остановите контейнеры, затем удалите папку `database/data/` и снова запустите проект. **Это удалит все данные базы данных.**
