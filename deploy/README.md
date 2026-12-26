# Деплой MIN CLI + сайт на VPS

Два контейнера: `min-cli` (комната, TCP 5550) и `web` (Caddy, сайт, 80/443).

## Первый запуск

```bash
apt update && apt install -y docker.io docker-compose-v2
git clone <MIN repo> /opt/min && cd /opt/min/deploy
git clone <site repo> /opt/min-site
cp .env.example .env && nano .env
docker compose up -d --build
```

## Первый запуск комнаты (один раз)

```bash
docker attach min-cli
min> create --name myroom --port 5550 --password <пароль>
```

Затем в `.env` выставить `MIN_CLI_STARTUP=host 1` и `docker compose up -d` —
после перезагрузок/апгрейдов комната перезапустится сама (баны, пароль, порт
восстанавливаются из .mr).

## Ежедневные операции

| Действие | Команда |
|---|---|
| Управление комнатой | `docker attach min-cli` (detach: Ctrl+P Ctrl+Q) |
| Обновить сайт | `git -C /opt/min-site pull` (подхватится сразу) |
| Обновить MIN | `git -C /opt/min pull && docker compose up -d --build` |
| Логи контейнера | `docker logs min-cli` |

## Примечания

- Комната: сырой TCP 5550 — шифрование на уровне сообщений (E2E), TLS на
  транспорте не нужен. Сайт: 80/443 через Caddy с автосертификатами.
- Данные (личность, комнаты, настройки) — в named volume `min-data`,
  переживают пересоздание контейнера.
- Виртуальный UFW/firewall: открыть 80, 443 и 5550-5555/tcp (диапазон рассчитан до 6 одновременно хостящихся комнат).
