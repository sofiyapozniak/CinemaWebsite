Подключение AIStor подготовлено в ветке feature/website-enhancements.

Изменены 21 существующий файл. MoviePage.jsx и MoviePage.css уже существовали
как незакоммиченные новые файлы до этой работы. В них добавлена только галерея.

- [.env.example](../.env.example)
- [README.md](../README.md)
- [docker-compose.yml](../docker-compose.yml)
- [database/init/01_schema.sql](../database/init/01_schema.sql)
- [client/src/App.jsx](../client/src/App.jsx)
- [client/src/components/MoviePage.jsx](../client/src/components/MoviePage.jsx)
- [client/src/components/MoviePage.css](../client/src/components/MoviePage.css)
- [server/src/CinemaWebsite.Api/Controllers/Movies/MoviesController.cs](../server/src/CinemaWebsite.Api/Controllers/Movies/MoviesController.cs)
- [server/src/CinemaWebsite.Api/Middleware/ExceptionHandlingMiddleware.cs](../server/src/CinemaWebsite.Api/Middleware/ExceptionHandlingMiddleware.cs)
- [server/src/CinemaWebsite.Api/Program.cs](../server/src/CinemaWebsite.Api/Program.cs)
- [server/src/CinemaWebsite.Api/Services/Tickets/QuestPdfTicketDocumentService.cs](../server/src/CinemaWebsite.Api/Services/Tickets/QuestPdfTicketDocumentService.cs)
- [server/src/CinemaWebsite.BLL/Extensions/ServiceCollectionExtensions.cs](../server/src/CinemaWebsite.BLL/Extensions/ServiceCollectionExtensions.cs)
- [server/src/CinemaWebsite.BLL/Models/Mapping/MovieMappingProfile.cs](../server/src/CinemaWebsite.BLL/Models/Mapping/MovieMappingProfile.cs)
- [server/src/CinemaWebsite.BLL/Models/Mapping/SessionMappingProfile.cs](../server/src/CinemaWebsite.BLL/Models/Mapping/SessionMappingProfile.cs)
- [server/src/CinemaWebsite.BLL/Models/Mapping/BookingMappingProfile.cs](../server/src/CinemaWebsite.BLL/Models/Mapping/BookingMappingProfile.cs)
- [server/src/CinemaWebsite.BLL/Services/Movies/MoviesService.cs](../server/src/CinemaWebsite.BLL/Services/Movies/MoviesService.cs)
- [server/src/CinemaWebsite.DAL/CinemaWebsite.DAL.csproj](../server/src/CinemaWebsite.DAL/CinemaWebsite.DAL.csproj)
- [server/src/CinemaWebsite.DAL/CinemaWebsiteDatabaseContext.cs](../server/src/CinemaWebsite.DAL/CinemaWebsiteDatabaseContext.cs)
- [server/src/CinemaWebsite.DAL/Configurations/MovieConfiguration.cs](../server/src/CinemaWebsite.DAL/Configurations/MovieConfiguration.cs)
- [server/src/CinemaWebsite.DAL/Schema/SchemaUpdates.cs](../server/src/CinemaWebsite.DAL/Schema/SchemaUpdates.cs)
- [server/src/CinemaWebsite.Data.Entities/Movie/Movie.cs](../server/src/CinemaWebsite.Data.Entities/Movie/Movie.cs)

Созданы 15 файлов, включая этот отчёт.

- [client/src/components/MovieDocuments.jsx](../client/src/components/MovieDocuments.jsx)
- [docker/minio/start.sh](../docker/minio/start.sh)
- [docker/minio/init.sh](../docker/minio/init.sh)
- [docker/minio/policy.json](../docker/minio/policy.json)
- [server/src/CinemaWebsite.Api/Controllers/Documents/DocumentsController.cs](../server/src/CinemaWebsite.Api/Controllers/Documents/DocumentsController.cs)
- [server/src/CinemaWebsite.BLL/Services/Documents/DocumentFileValidator.cs](../server/src/CinemaWebsite.BLL/Services/Documents/DocumentFileValidator.cs)
- [server/src/CinemaWebsite.BLL/Services/Documents/DocumentsService.cs](../server/src/CinemaWebsite.BLL/Services/Documents/DocumentsService.cs)
- [server/src/CinemaWebsite.DAL/Abstractions/IObjectStorage.cs](../server/src/CinemaWebsite.DAL/Abstractions/IObjectStorage.cs)
- [server/src/CinemaWebsite.DAL/Configurations/DocumentConfiguration.cs](../server/src/CinemaWebsite.DAL/Configurations/DocumentConfiguration.cs)
- [server/src/CinemaWebsite.DAL/Schema/DocumentSchema.cs](../server/src/CinemaWebsite.DAL/Schema/DocumentSchema.cs)
- [server/src/CinemaWebsite.DAL/Storage/MinioOptions.cs](../server/src/CinemaWebsite.DAL/Storage/MinioOptions.cs)
- [server/src/CinemaWebsite.DAL/Storage/MinioObjectStorage.cs](../server/src/CinemaWebsite.DAL/Storage/MinioObjectStorage.cs)
- [server/src/CinemaWebsite.Data.Entities/Document/Document.cs](../server/src/CinemaWebsite.Data.Entities/Document/Document.cs)
- [server/tests/CinemaWebsite.Tests/Documents/DocumentTests.cs](../server/tests/CinemaWebsite.Tests/Documents/DocumentTests.cs)
- [docs/MINIO_IMPLEMENTATION.md](../docs/MINIO_IMPLEMENTATION.md)

Прежние изменения сохранены. Файлы .gitignore, AuthModal.jsx, AdminUsers.jsx,
AdminUsers.css, Booking.css и BookingModal.jsx в этой работе не редактировались.
В App.jsx добавлены импорт и компонент управления файлами при редактировании фильма.

Проверки завершены успешно.

- Backend и тестовый проект собираются без ошибок и предупреждений.
- 264 теста проходят, включая 17 новых проверок документов.
- npm run build и npm run lint проходят.
- Проверка git diff --check для изменённых в этой задаче отслеживаемых файлов чистая.
  Общая проверка отмечает прежние окончания строк в AdminUsers.css, они сохранены.
- Тестовый runner сообщает об отсутствии VSTEST_ARTIFACTS_DIRECTORY и использует
  временный каталог. Это не ошибка тестов.

Интеграционные тесты и QuestPdf исключены фильтром. PostgreSQL, Docker, приложение
и браузер не запускались. Лицензия и реальные секреты не читались и не использовались.

Решения и порядок первого запуска приведены в README. SDK закреплён на AWSSDK.S3
4.0.7.13. Таблица добавляется через SchemaUpdates и начальную SQL-схему, без EF Migrations.
Новые документы получают URL API, старые ссылки и файлы остаются резервным источником.
Проверены модель EF и совпадение SQL, но выполнение SQL на сервере ещё не проверялось.

Остаются проверки образов и лицензии, первый запуск с отдельным подтверждением,
проверки S3 и SQL на тестовой БД, перемотки видео, PDF и сохранности volume после
перезапуска. Полной атомарности между S3 и PostgreSQL нет. Сценарии компенсации
и повторного удаления описаны в README. Интерфейс PDF пока синхронный, ожидание
постера ограничено. Проверка сигнатуры файлов не заменяет полную проверку декодирования.
