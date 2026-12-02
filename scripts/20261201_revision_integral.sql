-- =====================================================================
-- 20261201 · Revisión integral (comparación con LOVI)
--   1. Historial de pedidos (línea de tiempo cliente / vendedor / admin)
--   2. Estado de la orden padre alineado con sus subórdenes (roll-up)
--   3. Stock reservado: se recalcula (las reservas de pedidos pagados
--      nunca se liberaban y se acumulaban)
--   4. Libro de Reclamaciones: respuesta del proveedor y vínculo al pedido
--   5. Suborden: tasa de comisión aplicada (foto del plan del vendedor)
--   6. Orden: motivo de cancelación
-- Idempotente: se puede ejecutar más de una vez.
-- =====================================================================
BEGIN;

-- ---------------------------------------------------------------------
-- 1. Historial de pedidos
-- ---------------------------------------------------------------------
CREATE TABLE IF NOT EXISTS xqm_venta.orden_historial (
    orden_historial_id  bigserial    PRIMARY KEY,
    orden_id            uuid         NOT NULL REFERENCES xqm_venta.orden (orden_id) ON DELETE CASCADE,
    suborden_id         uuid         NULL     REFERENCES xqm_venta.suborden (suborden_id) ON DELETE CASCADE,
    estado              varchar(30)  NOT NULL,
    titulo              varchar(150) NOT NULL,
    detalle             varchar(500) NULL,
    actor               varchar(15)  NOT NULL DEFAULT 'SISTEMA',
    usuario_id          uuid         NULL     REFERENCES xqm_seguridad.usuario (usuario_id) ON DELETE SET NULL,
    fecha               timestamptz  NOT NULL DEFAULT now(),
    CONSTRAINT chk_orden_historial_actor
        CHECK (actor IN ('SISTEMA', 'CLIENTE', 'VENDEDOR', 'ADMIN', 'PASARELA'))
);

CREATE INDEX IF NOT EXISTS idx_orden_historial_orden
    ON xqm_venta.orden_historial (orden_id, fecha);
CREATE INDEX IF NOT EXISTS idx_orden_historial_suborden
    ON xqm_venta.orden_historial (suborden_id) WHERE suborden_id IS NOT NULL;

-- Relleno inicial para pedidos que aún no tienen historial.
WITH sin_historial AS (
    SELECT o.*
    FROM xqm_venta.orden o
    WHERE NOT EXISTS (SELECT 1 FROM xqm_venta.orden_historial h WHERE h.orden_id = o.orden_id)
)
INSERT INTO xqm_venta.orden_historial (orden_id, estado, titulo, detalle, actor, fecha)
SELECT o.orden_id, 'PENDIENTE_PAGO', 'Pedido creado', 'Registro inicial', 'CLIENTE', o.fecha
FROM sin_historial o
UNION ALL
SELECT o.orden_id, 'PAGADA', 'Pago confirmado',
       'Registro inicial' || COALESCE(' · ' || t.metodo_pago, ''), 'PASARELA', t.fecha
FROM sin_historial o
JOIN LATERAL (
    SELECT tt.fecha, tt.metodo_pago
    FROM xqm_pago.transaccion tt
    WHERE tt.orden_id = o.orden_id AND tt.tipo = 1 AND tt.estado IN (3, 5)
    ORDER BY tt.fecha
    LIMIT 1
) t ON TRUE
UNION ALL
SELECT o.orden_id, 'CANCELADA', 'Pedido cancelado', 'Registro inicial (fecha aproximada)', 'SISTEMA',
       COALESCE((SELECT max(tt.fecha) FROM xqm_pago.transaccion tt WHERE tt.orden_id = o.orden_id), o.fecha)
FROM sin_historial o
WHERE o.estado = 6;

-- Hitos por suborden (envío / listo para recoger / entrega).
INSERT INTO xqm_venta.orden_historial (orden_id, suborden_id, estado, titulo, detalle, actor, fecha)
SELECT s.orden_id, s.suborden_id, 'EN_CAMINO',
       CASE WHEN o.modalidad_entrega = 'recojo' THEN 'Listo para recoger' ELSE 'Pedido enviado' END,
       'Registro inicial · ' || s.numero_suborden, 'VENDEDOR', s.fecha_envio
FROM xqm_venta.suborden s
JOIN xqm_venta.orden o ON o.orden_id = s.orden_id
WHERE s.fecha_envio IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM xqm_venta.orden_historial h
                  WHERE h.suborden_id = s.suborden_id AND h.estado = 'EN_CAMINO');

INSERT INTO xqm_venta.orden_historial (orden_id, suborden_id, estado, titulo, detalle, actor, fecha)
SELECT s.orden_id, s.suborden_id, 'ENTREGADA', 'Pedido entregado',
       'Registro inicial · ' || s.numero_suborden, 'VENDEDOR', s.fecha_entrega
FROM xqm_venta.suborden s
WHERE s.fecha_entrega IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM xqm_venta.orden_historial h
                  WHERE h.suborden_id = s.suborden_id AND h.estado = 'ENTREGADA');

-- ---------------------------------------------------------------------
-- 2. Roll-up del estado de la orden a partir de sus subórdenes
--    Orden:    1 PendientePago, 2 Pagada, 3 EnPreparacion, 4 EnCamino,
--              5 Entregada, 6 Cancelada, 7 Disputada
--    Suborden: 1 Pendiente, 2 EnPreparacion, 3 EnCamino, 4 Entregada,
--              5 Cancelada, 6 EnDisputa
-- ---------------------------------------------------------------------
WITH resumen AS (
    SELECT s.orden_id,
           count(*) FILTER (WHERE s.estado <> 5)                 AS activas,
           count(*) FILTER (WHERE s.estado = 4)                  AS entregadas,
           count(*) FILTER (WHERE s.estado IN (3, 4))            AS despachadas
    FROM xqm_venta.suborden s
    GROUP BY s.orden_id
)
UPDATE xqm_venta.orden o
SET estado = CASE
                 WHEN r.activas > 0 AND r.entregadas = r.activas  THEN 5
                 WHEN r.activas > 0 AND r.despachadas = r.activas THEN 4
                 WHEN r.despachadas > 0                            THEN 3
                 ELSE o.estado
             END
FROM resumen r
WHERE r.orden_id = o.orden_id
  AND o.estado IN (2, 3, 4);

-- ---------------------------------------------------------------------
-- 3. Stock reservado = unidades en pedidos pendientes de pago.
--    (cantidad_disponible ya excluye lo reservado en este modelo)
-- ---------------------------------------------------------------------
UPDATE xqm_catalogo.stock st
SET cantidad_reservada = COALESCE(p.unidades, 0)
FROM (
    SELECT v.variante_id,
           (SELECT sum(io.cantidad)
              FROM xqm_venta.item_orden io
              JOIN xqm_venta.suborden su ON su.suborden_id = io.suborden_id
              JOIN xqm_venta.orden o     ON o.orden_id = su.orden_id
             WHERE io.variante_id = v.variante_id
               AND o.estado = 1
               AND io.tipo_producto <> 2) AS unidades
    FROM xqm_catalogo.variante_producto v
) p
WHERE p.variante_id = st.variante_id
  AND st.cantidad_reservada <> COALESCE(p.unidades, 0);

-- ---------------------------------------------------------------------
-- 4. Libro de Reclamaciones: respuesta y vínculos
-- ---------------------------------------------------------------------
ALTER TABLE xqm_soporte.libro_reclamacion
    ADD COLUMN IF NOT EXISTS respuesta            text        NULL,
    ADD COLUMN IF NOT EXISTS fecha_respuesta      timestamptz NULL,
    ADD COLUMN IF NOT EXISTS respondido_por       uuid        NULL,
    ADD COLUMN IF NOT EXISTS respuesta_enviada_en timestamptz NULL,
    ADD COLUMN IF NOT EXISTS orden_id             uuid        NULL,
    ADD COLUMN IF NOT EXISTS vendedor_id          integer     NULL,
    ADD COLUMN IF NOT EXISTS direccion_ip         varchar(45) NULL;

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_libro_reclamacion_respondido_por') THEN
        ALTER TABLE xqm_soporte.libro_reclamacion
            ADD CONSTRAINT fk_libro_reclamacion_respondido_por
            FOREIGN KEY (respondido_por) REFERENCES xqm_seguridad.usuario (usuario_id) ON DELETE SET NULL;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_libro_reclamacion_orden') THEN
        ALTER TABLE xqm_soporte.libro_reclamacion
            ADD CONSTRAINT fk_libro_reclamacion_orden
            FOREIGN KEY (orden_id) REFERENCES xqm_venta.orden (orden_id) ON DELETE SET NULL;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_libro_reclamacion_vendedor') THEN
        ALTER TABLE xqm_soporte.libro_reclamacion
            ADD CONSTRAINT fk_libro_reclamacion_vendedor
            FOREIGN KEY (vendedor_id) REFERENCES xqm_vendedor.vendedor (vendedor_id) ON DELETE SET NULL;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_libro_reclamacion_estado') THEN
        ALTER TABLE xqm_soporte.libro_reclamacion
            ADD CONSTRAINT chk_libro_reclamacion_estado CHECK (estado IN ('pendiente', 'respondido'));
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_libro_reclamacion_respuesta') THEN
        ALTER TABLE xqm_soporte.libro_reclamacion
            ADD CONSTRAINT chk_libro_reclamacion_respuesta
            CHECK (estado <> 'respondido' OR (respuesta IS NOT NULL AND fecha_respuesta IS NOT NULL));
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS idx_libro_reclamacion_vendedor
    ON xqm_soporte.libro_reclamacion (vendedor_id) WHERE vendedor_id IS NOT NULL;

-- Vincula hojas existentes con su pedido (por número de orden o de suborden).
UPDATE xqm_soporte.libro_reclamacion lr
SET orden_id = o.orden_id
FROM xqm_venta.orden o
WHERE lr.orden_id IS NULL AND lr.numero_orden IS NOT NULL
  AND upper(trim(lr.numero_orden)) = o.numero_orden;

UPDATE xqm_soporte.libro_reclamacion lr
SET orden_id = s.orden_id, vendedor_id = s.vendedor_id
FROM xqm_venta.suborden s
WHERE lr.vendedor_id IS NULL AND lr.numero_orden IS NOT NULL
  AND upper(trim(lr.numero_orden)) = s.numero_suborden;

-- ---------------------------------------------------------------------
-- 5. Suborden: tasa de comisión aplicada (porcentaje)
-- ---------------------------------------------------------------------
ALTER TABLE xqm_venta.suborden
    ADD COLUMN IF NOT EXISTS tasa_comision numeric(5,2) NULL;

UPDATE xqm_venta.suborden
SET tasa_comision = CASE WHEN subtotal > 0 THEN round(monto_comision * 100 / subtotal, 2) ELSE 10 END
WHERE tasa_comision IS NULL;

-- ---------------------------------------------------------------------
-- 6. Orden: motivo de cancelación
-- ---------------------------------------------------------------------
ALTER TABLE xqm_venta.orden
    ADD COLUMN IF NOT EXISTS motivo_cancelacion varchar(500) NULL;

COMMIT;
