-- Idempotencia por tienda: el mismo estado puede avisarse una vez por cada suborden.
-- suborden_id = 00000000-0000-0000-0000-000000000000 cuando el correo es de toda la orden.

ALTER TABLE xqm_venta.correo_pedido_enviado
    ADD COLUMN IF NOT EXISTS suborden_id uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';

ALTER TABLE xqm_venta.correo_pedido_enviado DROP CONSTRAINT IF EXISTS pk_correo_pedido_enviado;
ALTER TABLE xqm_venta.correo_pedido_enviado
    ADD CONSTRAINT pk_correo_pedido_enviado PRIMARY KEY (orden_id, plantilla, suborden_id);

ALTER TABLE xqm_venta.correo_pedido_enviado ALTER COLUMN suborden_id DROP DEFAULT;
