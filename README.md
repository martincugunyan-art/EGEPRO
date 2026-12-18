# EGE 80+ ULTRA

Настольное приложение для подготовки к профильной математике, русскому языку и информатике. Проект предназначен для Windows и строится на **C# / .NET 8 / WPF / MVVM**, а не на браузерной оболочке.

> **Текущий статус:** snapshot активной разработки, не релиз. Windows CI подтверждает Release build, **48/48 xUnit-тестов**, self-contained publish для `win-x64` и smoke-запуск опубликованного EXE: DI, SQLite, темы, навигация по 16 разделам и очистка API-ключа. Артефакт `EGE80Plus-windows-x64` содержит приложение и `SHA256SUMS.txt`. Это не доказательство корректности всех пользовательских сценариев; установщик и source ZIP пока не публикуются.

## Что заложено в исходниках

- 16 разделов shell: главная, план, диагностика, урок, дерево навыков, книга ошибок, боссы, пробник, прогресс, магазин, Python/алгоритмы, 3D-математика, сочинения, календарь, AI-тьютор и настройки.
- Каталог из 3 предметов, 67 тем, 171 авторское задание и 60 детерминированных generated-вариантов (231 задание); связи prerequisite и boss-наборы.
- Основная программа уроков по умолчанию использует только комплексные `Advanced/Exam`-задания: 36 новых авторских модулей (по 12 на предмет), подробные шаги решений и развёрнутые ответы с human review. Фундамент остаётся в отдельном режиме диагностики и повторения ошибок; прежние 60 generated ID и seed-схема сохранены.
- EF Core + SQLite: профили, попытки, ошибки, повторения, прогресс тем, миссии, боссы, достижения, календарь, черновики и пробные экзамены.
- RPG-контур: XP/уровни, achievement XP, coin ledger с UTC daily cap, wallet, покупки и экипировка бейджей. Интеграционные тесты проверяют idempotency и чтение наград через новую SQLite connection; это не доказательство полноты всех игровых сценариев.
- Локальные объяснения, диагностика, адаптивный план, spaced repetition, XP/уровни и прогноз. Прогноз требует минимум три завершённых пробника с конвертированным тестовым баллом и не обещает 80+.
- Графики, численные производные/касательные/пересечения, Math.NET-статистика и HelixToolkit 3D-фигуры.
- Python Code Lab: отдельный процесс, таймаут, ограничение вывода и статическая политика. Это **не полная OS-песочница**; опасный код нельзя считать безопасным только из-за regex-фильтра.
- Essay editor с локальными эвристиками и явным warning: автоматический разбор не заменяет эксперта и официальную проверку.
- AI router: локальный каталог работает без ключа; подключённый OpenAI-совместимый API используется только при корректном HTTPS/loopback endpoint, модели и сохранённом секрете. DPAPI доступен на Windows.
- Импорт пользовательских вариантов с явными метаданными года/источника. Авторские задания не маркируются как официальные материалы ФИПИ.

## Проекты

| Проект | Назначение |
|---|---|
| `EgeUltra.App` | WPF shell, темы, navigation, DI, ViewModels и Views |
| `EgeUltra.Core` | модели, каталоги, grading, обучение и exams |
| `EgeUltra.Mathematics` | математика, parser формул, графики, геометрия, статистика |
| `EgeUltra.Russian` | русский язык, эссе и синтаксис |
| `EgeUltra.Informatics` | информатика, алгоритмы и Python runner |
| `EgeUltra.AI` | local/API tutors и secret store |
| `EgeUltra.Adaptive` | диагностика, placement, планирование и dashboard |
| `EgeUltra.Storage` | SQLite, EF Core, repositories, migrations и portability |
| `EgeUltra.Visualization` | LiveCharts2 и HelixToolkit controls |
| `EgeUltra.Progression` | XP, уровни, награды и достижения |
| `EgeUltra.Tests` | xUnit-тесты домена и SQLite-интеграции |

## Сборка на Windows

Требуются Windows 10/11 x64, .NET 8 SDK и доступ к NuGet для первого restore.

```powershell
dotnet restore EGEPRO.sln
dotnet build EGEPRO.sln -c Release
dotnet test tests/EgeUltra.Tests/EgeUltra.Tests.csproj -c Release
dotnet run --project src/EgeUltra.App/EgeUltra.App.csproj
```

Self-contained publish:

```powershell
dotnet publish src/EgeUltra.App/EgeUltra.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -o artifacts/EGE80Plus
```

GitHub Actions workflow `windows.yml` выполняет restore, Release build, xUnit, publish и smoke-тест на `windows-2022`. После успешного job публикуются артефакты `EGE80Plus-windows-x64` (self-contained приложение и `SHA256SUMS.txt`) и `EGE80Plus-test-results` (TRX). Их можно скачать со страницы конкретного Actions run. Smoke-тест запускает именно опубликованный EXE с `--smoke-test`, использует временную SQLite-базу и не затрагивает профиль пользователя; локальный XML/syntax check не заменяет Windows CI.

## Данные, offline и безопасность

- Основные учебные данные и SQLite работают без сети. API-ключ не нужен для локального режима.
- Локальная база и backup создаются в пользовательском каталоге данных; не коммитьте `*.db`, backup или секреты.
- API-ключ передаётся только в secret store; не храните его в XAML, JSON-export или репозитории.
- Перед запуском чужого Python-кода используйте отдельную Windows-пользователя/VM с ограниченными правами. Текущие процессные лимиты и фильтры снижают риск, но не гарантируют изоляцию.
- Для реальных материалов ФИПИ указывайте год, URL/файл и версию спецификации. Не выдавайте авторский вариант за официальную демоверсию.

## Тестирование

Тесты находятся в `tests/EgeUltra.Tests`: каталоги и связи, grader, XP/повторения, human-review и владение профилем, exam ownership/deadline, placement, план, диагностика, боссы, exams/forecast, importer, математика, алгоритмы, Python policy, эссе, Main Program и SQLite backup/JSON round-trip. На Windows runner выполнены **48 из 48 тестов**; TRX сохраняется даже при падении. Дополнительный smoke published EXE проверяет startup, DI, SQLite, три темы, открытие 16 разделов и очистку `PasswordBox`/DPAPI после удаления API-ключа, но не заменяет ручную проверку команд, внешних API и сценариев с реальными данными.

## Лицензия и материалы

Собственный код проекта можно развивать в этом репозитории. Права на официальные задания и материалы ФИПИ принадлежат их правообладателям; перед добавлением таких материалов проверьте условия использования и источник.
