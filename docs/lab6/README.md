# Лаб6 — тестування та валідація

Перевірено 05–06.12.2026. [Зафіксована версія](https://github.com/laanji/MathHub/tree/lab6-validation-v2). Початковий результат Лаб5 збережено тегом `lab5-final`, Лаб4 — `lab4-mvp`.

## Результати

| Набір | Результат | Доказ |
|---|---|---|
| Unit | 224/224, 0 skipped | [unit.json](unit.json), `tests/MathHub.Tests` |
| Компоненти API | 34/34 | [components.json](components.json) |
| Конкурентні транзакції й час | 10/10 | [transactions.json](transactions.json) |
| Регресія сесій/JWT/refresh | 8/8 | [auth-regression.json](auth-regression.json) |
| Наскрізний навчальний цикл | 25 контрольних перевірок | [integration.json](integration.json) |
| Браузер | 20 сценаріїв, 40 розмірних комбінацій | [browser.json](browser.json), [screens](screens) |
| Повторний вхід на Release | 3 перевірки | [final-browser.json](final-browser.json) |
| Auth throttling | 20 × 401, 5 × 429; Retry-After | [rate-limit.json](rate-limit.json) |
| 200 діагностик | 200/200, без HTTP-помилок | [performance.json](performance.json) |
| GET, 50 зап./с | 1000/1000; p95 66.1 мс | [performance.json](performance.json) |
| Backup/restore | 25 таблиць, кількості збігаються | [backup.json](backup.json) |

Фінальна відповідь діагностики: p95 1327.39 мс, максимум 1409.28 мс. Генератор, API й PostgreSQL — на одному Windows-комп’ютері; навантаження не визначає виробничу місткість.

NFR-16 у Лаб1 стосується бізнес-логіки рейтингу, підбору й місткості груп. Оголошена доменна область: всі файли `Assessment/Domain`, `Groups/Domain` та `IGroupMatchingStrategy.cs`. Unit-покриття — **145/150 рядків (96,67%)**, ціль ≥70% виконано для цієї області; [перелік файлів і SHA-256](business-coverage.json). Це перерахунок збереженого unit Cobertura, без нового прогону та без зміни продукційного коду.

Широке unit-покриття залежностей залишається **8,7%**, API — **44,86%**, об’єднання рядків — **45,61%**. Це окремі показники з іншими областями; вони не підміняють NFR-16. Згенеровані Designer/ModelSnapshot виключено, написані вручну міграції збережено у широкій області. Branch coverage двох збирачів не об’єднується.

**Прогалини валідації:** NFR-01 називає каталоги/розклад та k6, тоді як виміряно GET прогресу через Python. Для NFR-02 час підтверджено лише для вхідного тесту. Для NFR-06 завершено 200 сесій, але умова «без деградації» без baseline на тій самій версії не доведена. [Повна звірка і відхилення .NET/EF Core 8 → 10](srs-alignment.md).

## Як повторити у VS Code

1. Відкрити корінь MathHub, Terminal → New Terminal → PowerShell.
2. Потрібні .NET SDK 10, Node.js 22+, Python 3.10+, довірений сертифікат localhost. Перший запуск потребує інтернету. `dotnet dev-certs https --trust` використовує штатний запит Windows про довіру.
3. Виконати:

```powershell
.\scripts\lab6\Run-Lab6.ps1
```

Для Python за іншим шляхом: `-Python 'C:\path\python.exe'`. Скрипт не запускає браузерні сценарії автоматично: їхній протокол наведено окремо. Всі автоматизовані набори виконуються послідовно; не запускайте дві копії runner одночасно.

Runner створює/повторно використовує **окрему** БД `mathhub_lab6_*`, адресу **https://localhost:5091**, приватні налаштування `.local/lab6/runtime.json` та локальні листи `.local/lab6/mail`. Основна `mathhub` і сайт 5081 не очищаються. Новий повтор додає нові синтетичні когорти, а не видаляє попередні дані.

Послідовність: unit + TRX/Cobertura → Release API із coverage → підготовка/25 acceptance → 34 компоненти → 10 транзакцій → 8 auth → flush і stop → Release без coverage → 200 діагностик та 50 GET/с → backup/restore → auth throttling → broad/domain coverage summaries → stop у finally.

Лише unit, без PostgreSQL:

```powershell
dotnet test tests/MathHub.Tests/MathHub.Tests.csproj -c Release --collect:"XPlat Code Coverage" --settings tests/coverage.runsettings --results-directory .local/lab6/unit --logger "trx;LogFileName=unit.trx"
```

Окрема браузерна демонстрація тестових ролей:

```powershell
.\scripts\lab6\Start-Lab6.ps1
python tests/api/prepare_scenarios.py
# Відкрити https://localhost:5091
# Дані тимчасових ролей — тільки .local/lab6/browser-fixtures.json
.\scripts\lab6\Stop-Lab6.ps1
```

Чинний вхід, неправильний пароль, reload, ролі, гість, діагностика, daily, оцінювання, платежі, мобільне меню й Tab/Enter описані в browser.json. Ширини: 360, 390, 768, 1366, 1920; сторінки: home/account/learning/progress/wallet/courses/teachers/support. Використано Chromium/IAB. Два релізи чотирьох браузерів та повний WCAG не підтверджені.

## Де результати та дані

Публічні JSON і справжні знімки — в цій папці. Повні журнали, TRX, Cobertura та dump — `.local/lab6`. `runtime.json`, `operator.json`, `browser-fixtures.json`, `load-fixtures.json` містять приватні тестові паролі/ключі/токени: **не комітити**. Статичні JSON у docs — зафіксований прогін, а не автоматичний показ поточного сервера.

Word/PDF звіту лежать у батьківській **SDLC**, поза MathHub. [Матриця 49 FR/17 NFR](requirements.md), [дефекти](defects.md), [широке покриття](coverage-summary.json), [доменне покриття](business-coverage.json), [звірка з ТЗ](srs-alignment.md), [маніфест](manifest.json).

## Межі висновків

Локальна робота групового навчального циклу перевірена. FCP при 10 Мбіт/с, місячний uptime 99,5%, повний WCAG, всі браузери не підтверджені; NFR-01/02/06 мають зазначені вище межі. Поріг NFR-16 виконано в оголошеному доменному ядрі, широке unit-покриття потребує розвитку. SMTP й реальні гроші не підключалися. Відкладені Exit/сертифікат/Level Up/ліги залишаються відкладеними. Це валідація фактичного обсягу, а не заява про повний production-реліз.
