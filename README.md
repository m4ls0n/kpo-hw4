# КПО ДЗ-4 
### Выполнил: Малапура Артемий Андреевич
### Группа: БПИ-247
Задание выполнено на C#: два микросервиса (Orders, Payments), взаимодействие через события в RabbitMQ, устойчивость через паттерны Outbox/Inbox, API Gateway, а также отдельный Frontend-сервис, получающий реалтайм-уведомления о смене статуса заказа через WebSocket (SignalR) и показывающий push-уведомления в браузере

---

## 1) Архитектура и сервисы

### Сервисы
- **ApiGateway** — единая точка входа (HTTP), проксирует запросы к сервисам.
- **OrdersService**
  - хранит заказы пользователя
  - создаёт заказ в статусе `NEW`
  - публикует событие `order.payment.requested` (через Outbox)
  - слушает событие `order.payment.completed` и переводит заказ в `FINISHED` / `CANCELLED`
  - отправляет realtime-уведомления на фронтенд по SignalR
- **PaymentsService**
  - хранит аккаунт и баланс пользователя
  - обрабатывает `order.payment.requested`
  - если денег хватает — списывает сумму и публикует `order.payment.completed` со статусом `FINISHED`
  - если денег не хватает — публикует `order.payment.completed` со статусом `CANCELLED`
- **Frontend**
  - отдельный docker-сервис
  - подключается к OrdersService по **SignalR**
  - показывает события в UI + пуш-уведомления (Browser Notification API)

### Инфраструктура
- **RabbitMQ** — транспорт для событий
- **PostgreSQL** — отдельная бд на сервис: `orders-db` и `payments-db`
- **Outbox/Inbox**
  - **Outbox**: события сначала сохраняются в бд, затем фоновой задачей публикуются в RabbitMQ
  - **Inbox**: входящие сообщения фиксируются как получено - обеспечивает идемпотентность

---

## 2) Запуск

```bash
docker compose up --build
```
### Остановка (с удалением данных БД и очередей):
```bash
docker compose down -v --remove-orphans
```

## 3) URLs (через API Gateway)

Gateway порт 8080:
- Payments
    - POST /payments/accounts — создать аккаунт (заголовок X-User-Id)
    - POST /payments/accounts/topup — пополнить баланс
    - GET /payments/accounts/balance — получить баланс
- Orders
    - POST /orders — создать заказ
    - GET /orders — список заказов пользователя
    - GET /orders/{orderId} — информация о заказе

UI (страница уведомлений / WebSocket) через Gateway
http://localhost:8080/ui

UI напрямую (frontend-сервис)
http://localhost:8083/

RabbitMQ Management UI (логин/пароль: guest / guest)
http://localhost:15672/

Swagger OrdersService
http://localhost:8081/swagger

Swagger PaymentsService
http://localhost:8082/swagger




## 4) Модель данных и статусы
- Orders
    - NEW — заказ создан, ожидается результат платежа
    - FINISHED — платеж успешен, заказ завершён
    - CANCELLED — платеж отклонён (например, недостаточно средств)
- Payments
    - аккаунт создаётся на пользователя (X-User-Id)
    - баланс хранится в БД PaymentsService

## 5) Реалтайм (WebSocket / SignalR) + Push Notifications

OrdersService поднимает SignalR Hub, а Frontend к нему подключается.
При изменении статуса заказа OrdersService отправляет событие на фронтенд, а фронтенд:
- добавляет запись в лог
- показывает browser push notification (если разрешено)

UI минимальный и предназначен для демонстрации:
- ввод userId
- кнопка подключения к realtime
- кнопка запроса разрешения уведомлений
- лог входящих событий

## 6) Как тестировать (3 сценария: NEW, FINISHED, CANCELLED)

Все эти запросы ниже я делал во второй консоли, пока в первой работает docker compose up --build

Общие переменные для удобства:
```bash
USER_ID="user-1"
BASE="http://localhost:8080"
H=(-H "X-User-Id: $USER_ID" -H "Content-Type: application/json")
```

Функция извлечения orderId из JSON (без jq):
```bash
get_id() { python3 -c 'import json,sys; print(json.loads(sys.stdin.read())["orderId"])'; }
```

Функция ожидания изменения статуса (NEW - FINISHED/CANCELLED):
```bash
wait_status() {
  local id="$1"
  for i in {1..20}; do
    st=$(curl -s "$BASE/orders/$id" -H "X-User-Id: $USER_ID" | python3 -c 'import json,sys; print(json.loads(sys.stdin.read())["status"])')
    echo "try $i: $st"
    [ "$st" != "NEW" ] && break
    sleep 1
  done
}
```
### Сценарий 0: подготовка
```bash
docker compose down -v --remove-orphans
docker compose up --build
```

### Сценарий 1: NEW (сразу после создания заказа)
1. Создать аккаунт:
```bash
curl -s -X POST "$BASE/payments/accounts" -H "X-User-Id: $USER_ID" ; echo
```
2. Пополнить:
```bash
curl -s -X POST "$BASE/payments/accounts/topup" "${H[@]}" -d '{"amount":1000}' ; echo
```
3. Создать заказ и убедиться, что он сначала NEW:
```bash
resp=$(curl -s -X POST "$BASE/orders" "${H[@]}" -d '{"amount":350,"description":"Test NEW"}')
echo "$resp"
orderId=$(echo "$resp" | get_id)
echo "orderId=$orderId"

curl -s "$BASE/orders/$orderId" -H "X-User-Id: $USER_ID" ; echo
```

### Сценарий 2: FINISHED (денег хватает)
```bash
resp=$(curl -s -X POST "$BASE/orders" "${H[@]}" -d '{"amount":350,"description":"Test FINISHED"}')
echo "$resp"
orderId=$(echo "$resp" | get_id)
echo "orderId=$orderId"

wait_status "$orderId"
curl -s "$BASE/orders/$orderId" -H "X-User-Id: $USER_ID" ; echo

# доп проверка, что баланс уменьшился
curl -s "$BASE/payments/accounts/balance" -H "X-User-Id: $USER_ID" ; echo
```

### Сценарий 3: CANCELLED (денег не хватает)
Создаём заказ на сумму, заведомо большую, чем баланс:
```bash
resp=$(curl -s -X POST "$BASE/orders" "${H[@]}" -d '{"amount":9999,"description":"Test CANCELLED (not enough money)"}')
echo "$resp"
orderId=$(echo "$resp" | get_id)
echo "orderId=$orderId"

wait_status "$orderId"
curl -s "$BASE/orders/$orderId" -H "X-User-Id: $USER_ID" ; echo

# доп проверка, что баланс не изменился
curl -s "$BASE/payments/accounts/balance" -H "X-User-Id: $USER_ID" ; echo
```

## 7) Проверка RabbitMQ
Показать очереди и количество сообщений:
```bash
docker compose exec rabbitmq rabbitmqctl list_queues name messages_ready messages_unacknowledged consumers
```

## 8) Логи и диагностика
```bash
docker compose logs --tail=200 orders
docker compose logs --tail=200 payments
docker compose logs --tail=200 gateway
docker compose logs --tail=200 frontend
```

## 9) На 10 баллов

- Frontend вынесен в отдельный сервис в Docker Compose (отдельный контейнер)
- Реализованы WebSocket (SignalR) уведомления о смене статуса заказа
- На фронтенде есть push-уведомления (Browser Notification API) при смене статуса
- Взаимодействие между Orders/Payments сделано через RabbitMQ события
- Для устойчивости реализованы Outbox/Inbox:
    - сообщения не теряются при временной недоступности брокера
    - обработка событий идемпотентна