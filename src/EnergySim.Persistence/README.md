# EnergySim.Persistence

| | |
|---|---|
| Zweck | Telemetrie aus RabbitMQ in InfluxDB speichern |
| Typ | Exe, Generic Host |
| Benutzt | Messaging, InfluxDB.Client |
| Start | `set -a; source .env; set +a; dotnet run --project src/EnergySim.Persistence` |
| Tests | `tests/EnergySim.UnitTests/PersistenceTests.cs` |
| Doku | `docs/contracts/influxdb.md`, `docs/user-documentation/history.md` |

- Config: `appsettings.json` (`Influx:Url/Org/Bucket`, `Rabbit:*`), Env: `RABBITMQ_USER`, `RABBITMQ_PASSWORD`, `INFLUXDB_TOKEN`
- Eigene durable Queue `energysim.persistence`, Ack erst nach dem Speichern
- InfluxDB weg: alle 20 s neu, `Bad` und abgelehnte Punkte: zählen, nicht speichern
- Stop: Ctrl+C, `quit`, SIGTERM
