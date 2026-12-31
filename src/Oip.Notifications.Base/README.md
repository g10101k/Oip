# Oip.Notifications.Base

Shared notification contracts and services for OIP modules.

Includes notification controllers, gRPC contracts, SignalR hub integration, channel abstractions and local notification service implementation.

## SMTP delivery

The local notification host runs one SMTP worker. Set `SmtpSettings:IsEnable` to `false` to disable sending.
`SmtpSettings:RetryCount` limits the total number of attempts, including the first one (default 5).
For temporary SMTP errors the worker waits `ProcessingIntervalMs` (default 100 ms) multiplied by the retry number.
Permanent SMTP rejections (5xx) end the attempt immediately.

For template notifications, the database records a pending delivery before the worker receives the message.
`SentAt` records SMTP acceptance. A failed delivery retains its error category and retry count.
The queue lives in memory. After a restart, check pending records against SMTP logs before retrying them manually.
The worker does not replay pending records automatically.
