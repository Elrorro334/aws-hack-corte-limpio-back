# ADR-0013: Enlace público con instantánea y PDF generado en el front

- **Estado:** Propuesto
- **Fecha:** 2026-12-13
- **Spec:** [007](../../specs/007-compartir-cotizacion/spec.md)

## Contexto

El aluminero necesita mandar la cotización a su cliente por WhatsApp. El cliente no tiene cuenta, debe poder verla y descargar un PDF membretado. Toda la API exige Cognito, salvo `/v1/salud`.

## Decisión

- **Enlace por token.** 32 bytes aleatorios en base64url (256 bits). El ítem público se guarda como `COMP#<sha256(token)>`. El token en claro solo vive en el ítem de la cotización del dueño, para que pueda volver a copiarlo. Hay un enlace activo por cotización, con vigencia, revocación y emisión de un enlace nuevo.
- **Instantánea congelada.** Al compartir, el back arma un DTO público mínimo (sin ids internos, descripción original, notas, preguntas ni claves de catálogo) con los importes guardados y el `precioUnitario` por partida calculado por el back. Si la cotización cambia, el dueño ve "desactualizado" y la actualiza conservando el token.
- **Ruta pública** `GET /v1/publico/cotizaciones/{token}` sin autorizador, con el WAF existente y una regla de tasa dedicada (300 por IP cada 5 minutos; el BFF llama desde las IP de Amplify, así que el front limita además por IP del cliente final). Responde 404 idéntico para todos los casos negativos, con `noindex`, `no-referrer` y `no-store`.
- **Bloqueo por pendientes en el back** (409 con la lista). El front solo lo anticipa.
- **WhatsApp** por el enlace universal `https://wa.me/?text=` (o `wa.me/52<número>`), que abre la app nativa. No se usa la API de WhatsApp Business.
- **PDF en el BFF del front** con `@react-pdf/renderer`, a partir de la instantánea. El back no genera PDF.

## Consecuencias

- El diseño de marca (vista pública y PDF) se mantiene en un solo repositorio.
- La Lambda .NET no suma dependencias nativas (SkiaSharp, fuentes) ni tiempo de arranque.
- El PDF cuesta cómputo del front (Amplify, pago por uso) solo cuando el cliente lo descarga.
- La regla de WAF nueva suma su cargo mensual fijo por regla (sin costo por hora). La alarma de bloqueos del WAF ya la cubre.
- Un enlace reenviado lo puede ver cualquiera que lo tenga hasta que expire o se revoque: es el modelo de "enlace para compartir". Se mitiga con vigencia, revocación y contador de vistas.

## Alternativas consideradas

- **PDF en el back con QuestPDF.** Se descartó: dependencias nativas en Lambda, diseño duplicado fuera del front y licencia comunitaria con condiciones de ingresos.
- **Lectura en vivo de la cotización en vez de instantánea.** Se descartó: el cliente vería cambios a medias o una cotización que volvió a quedar incompleta.
- **Token firmado sin estado (JWT).** Se descartó: no se puede revocar sin una lista de revocación, que de todos modos requiere almacenamiento.
