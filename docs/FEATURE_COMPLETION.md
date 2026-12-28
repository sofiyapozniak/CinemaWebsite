Этап завершения страниц, отзывов, форм и административной панели

Реализованы в коде маршруты /movies/{id}, загрузка подробностей и жанров, отзывы,
собственный рейтинг, редактирование своего отзыва, проверка оплаченного прошедшего
сеанса, серверный поиск пользователей с пагинацией и четыре графика статистики.
Существующие компоненты страницы и админки использованы повторно.

Ошибки API унифицированы для форм. У регистрации и отзывов есть сообщения возле
полей, у остальных форм — общие заметные сообщения. Повторные запросы во время
отправки блокируются. При гонке регистраций уникальность email возвращает понятную
ошибку. Политика Gmail и существующие требования к паролю сохранены.

Изменены 23 файлов этого этапа.

- [README.md](../README.md)
- [client/Dockerfile](../client/Dockerfile)
- [client/src/App.jsx](../client/src/App.jsx)
- [client/src/AuthModal.jsx](../client/src/AuthModal.jsx)
- [client/src/api.js](../client/src/api.js)
- [client/src/components/MoviePage.jsx](../client/src/components/MoviePage.jsx)
- [client/src/components/AdminUsers.jsx](../client/src/components/AdminUsers.jsx)
- [client/src/components/AdminSessions.jsx](../client/src/components/AdminSessions.jsx)
- [client/src/components/Profile.jsx](../client/src/components/Profile.jsx)
- [client/src/components/MovieDocuments.jsx](../client/src/components/MovieDocuments.jsx)
- [database/init/01_schema.sql](../database/init/01_schema.sql)
- [server/src/CinemaWebsite.Api/Controllers/AdminUsers/AdminUsersController.cs](../server/src/CinemaWebsite.Api/Controllers/AdminUsers/AdminUsersController.cs)
- [server/src/CinemaWebsite.Api/Controllers/Movies/MoviesController.cs](../server/src/CinemaWebsite.Api/Controllers/Movies/MoviesController.cs)
- [server/src/CinemaWebsite.BLL/Extensions/ServiceCollectionExtensions.cs](../server/src/CinemaWebsite.BLL/Extensions/ServiceCollectionExtensions.cs)
- [server/src/CinemaWebsite.BLL/Models/Mapping/MovieMappingProfile.cs](../server/src/CinemaWebsite.BLL/Models/Mapping/MovieMappingProfile.cs)
- [server/src/CinemaWebsite.BLL/Models/Movies/MovieResponse.cs](../server/src/CinemaWebsite.BLL/Models/Movies/MovieResponse.cs)
- [server/src/CinemaWebsite.BLL/Services/Auth/AuthService.cs](../server/src/CinemaWebsite.BLL/Services/Auth/AuthService.cs)
- [server/src/CinemaWebsite.BLL/Services/Movies/IMoviesService.cs](../server/src/CinemaWebsite.BLL/Services/Movies/IMoviesService.cs)
- [server/src/CinemaWebsite.BLL/Services/Movies/MoviesService.cs](../server/src/CinemaWebsite.BLL/Services/Movies/MoviesService.cs)
- [server/src/CinemaWebsite.BLL/Services/Users/IAdminUsersService.cs](../server/src/CinemaWebsite.BLL/Services/Users/IAdminUsersService.cs)
- [server/src/CinemaWebsite.BLL/Services/Users/AdminUsersService.cs](../server/src/CinemaWebsite.BLL/Services/Users/AdminUsersService.cs)
- [server/src/CinemaWebsite.DAL/CinemaWebsiteDatabaseContext.cs](../server/src/CinemaWebsite.DAL/CinemaWebsiteDatabaseContext.cs)
- [server/src/CinemaWebsite.DAL/Schema/SchemaUpdates.cs](../server/src/CinemaWebsite.DAL/Schema/SchemaUpdates.cs)

Созданы 18 файлов, включая этот отчёт.

- [client/nginx.conf](../client/nginx.conf)
- [client/src/components/MovieReviews.jsx](../client/src/components/MovieReviews.jsx)
- [client/src/components/AdminStatistics.jsx](../client/src/components/AdminStatistics.jsx)
- [client/src/components/FeaturePanels.css](../client/src/components/FeaturePanels.css)
- [client/src/utils/apiErrors.js](../client/src/utils/apiErrors.js)
- [client/src/utils/apiErrors.test.js](../client/src/utils/apiErrors.test.js)
- [server/src/CinemaWebsite.Data.Entities/Review/Review.cs](../server/src/CinemaWebsite.Data.Entities/Review/Review.cs)
- [server/src/CinemaWebsite.DAL/Configurations/ReviewConfiguration.cs](../server/src/CinemaWebsite.DAL/Configurations/ReviewConfiguration.cs)
- [server/src/CinemaWebsite.DAL/Schema/ReviewSchema.cs](../server/src/CinemaWebsite.DAL/Schema/ReviewSchema.cs)
- [server/src/CinemaWebsite.BLL/Services/Reviews/ReviewRules.cs](../server/src/CinemaWebsite.BLL/Services/Reviews/ReviewRules.cs)
- [server/src/CinemaWebsite.BLL/Services/Reviews/ReviewsService.cs](../server/src/CinemaWebsite.BLL/Services/Reviews/ReviewsService.cs)
- [server/src/CinemaWebsite.BLL/Services/Statistics/StatisticsService.cs](../server/src/CinemaWebsite.BLL/Services/Statistics/StatisticsService.cs)
- [server/src/CinemaWebsite.Api/Controllers/Reviews/ReviewsController.cs](../server/src/CinemaWebsite.Api/Controllers/Reviews/ReviewsController.cs)
- [server/src/CinemaWebsite.Api/Controllers/Statistics/StatisticsController.cs](../server/src/CinemaWebsite.Api/Controllers/Statistics/StatisticsController.cs)
- [server/tests/CinemaWebsite.Tests/Reviews/ReviewRulesTests.cs](../server/tests/CinemaWebsite.Tests/Reviews/ReviewRulesTests.cs)
- [server/tests/CinemaWebsite.Tests/Reviews/ReviewSchemaTests.cs](../server/tests/CinemaWebsite.Tests/Reviews/ReviewSchemaTests.cs)
- [server/tests/CinemaWebsite.Tests/Statistics/StatisticsRulesTests.cs](../server/tests/CinemaWebsite.Tests/Statistics/StatisticsRulesTests.cs)
- [docs/FEATURE_COMPLETION.md](../docs/FEATURE_COMPLETION.md)

Схема PostgreSQL дополнена только reviews с FK, ограничениями и индексами.
Начальный SQL и SchemaUpdates согласованы тестом. SQL не выполнялся.

Автоматические проверки

- Backend и тестовый проект собираются без ошибок и предупреждений.
- Прошли 295 backend-тестов, из них 20 новых для отзывов, схемы и статистики.
- Прошли 10 JavaScript-тестов, из них 5 новых для обработки ошибок, 5 прежних для таймера.
- frontend build и ESLint прошли.
- Интеграционные тесты и QuestPdf исключены фильтром. Файлы интеграционных тестов не изменены.
- VSTest использует временный каталог вместо отсутствующего VSTEST_ARTIFACTS_DIRECTORY,
  это информационное сообщение и не падение тестов.

Реальная работа API, SQL, транзакций, Nginx, MinIO и браузера после этих изменений
не проверялась. Docker и приложение не запускались, подключений к основной или
тестовой PostgreSQL не было. Поэтому функции считаются реализованными в коде и
проверенными сборкой и unit-тестами, но не прошедшими сквозную приёмку.

Оставшиеся ограничения

- Интеграция Кинопоиска отложена, подтверждённый официальный публичный API не найден.
  Парсинга, стороннего ключа и фиктивного рейтинга нет.
- mooon.by не удалось открыть инструментом просмотра. Развита существующая тёмная
  стилистика кинотеатра, точное визуальное соответствие этому сайту не подтверждено.
- Сообщения возле конкретных полей реализованы в регистрации и отзывах. Другие формы
  используют общую область ошибок. Подробный интерфейс всех форм требует проверки в браузере.
- Статистика билетов использует дату создания бронирования, выручка — дату операции.
  Разницу для удержаний и правила возвратов описывает README.
- Новые SQL-запросы и конкурентные отзывы требуют проверки на PostgreSQL.
- Прежние отложенные вопросы интеграционных тестов MinIO не исправлялись в этом этапе
  (регистрация тестового IObjectStorage и вложенная транзакция при создании фильма).

Код удержания, таймер, SDK MinIO и потоковая выдача файлов не переписывались.
Изменение MovieDocuments ограничено сообщениями ошибок и блокировкой повторной отправки.
В MoviesService добавлено только чтение подробностей фильма. Секреты и лицензии
не читались и не использовались. Коммитов и push нет.
