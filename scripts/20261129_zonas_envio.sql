-- Zonas de envío, coberturas y tarifas por método.
-- Cupón de pedido: fecha de inicio.

BEGIN;

CREATE TABLE IF NOT EXISTS xqm_venta.zona_envio (
    zona_envio_id serial PRIMARY KEY,
    nombre        varchar(150) NOT NULL,
    descripcion   varchar(400),
    orden         integer NOT NULL DEFAULT 0,
    activa        boolean NOT NULL DEFAULT true
);

CREATE TABLE IF NOT EXISTS xqm_venta.zona_envio_cobertura (
    zona_envio_cobertura_id serial PRIMARY KEY,
    zona_envio_id           integer NOT NULL REFERENCES xqm_venta.zona_envio (zona_envio_id) ON DELETE CASCADE,
    departamento_codigo     char(2),
    provincia_codigo        char(4),
    distrito_codigo         char(6)
);

CREATE INDEX IF NOT EXISTS ix_zona_cobertura_zona
    ON xqm_venta.zona_envio_cobertura (zona_envio_id);

CREATE TABLE IF NOT EXISTS xqm_venta.tarifa_envio (
    tarifa_envio_id         serial PRIMARY KEY,
    zona_envio_id           integer NOT NULL REFERENCES xqm_venta.zona_envio (zona_envio_id) ON DELETE CASCADE,
    metodo_envio_id         integer NOT NULL REFERENCES xqm_venta.metodo_envio (metodo_envio_id) ON DELETE CASCADE,
    precio                  numeric(10,2) NOT NULL DEFAULT 0,
    tiempo_estimado_dias    integer,
    activa                  boolean NOT NULL DEFAULT true,
    CONSTRAINT uq_tarifa_zona_metodo UNIQUE (zona_envio_id, metodo_envio_id)
);

ALTER TABLE xqm_venta.cupon_pedido
    ADD COLUMN IF NOT EXISTS fecha_inicio timestamptz;

INSERT INTO xqm_venta.zona_envio (nombre, descripcion, orden, activa)
SELECT 'Lima Metropolitana', 'Lima y Callao', 1, true
WHERE NOT EXISTS (SELECT 1 FROM xqm_venta.zona_envio WHERE nombre = 'Lima Metropolitana');

INSERT INTO xqm_venta.zona_envio (nombre, descripcion, orden, activa)
SELECT 'Resto del Perú', 'Cualquier otro departamento', 2, true
WHERE NOT EXISTS (SELECT 1 FROM xqm_venta.zona_envio WHERE nombre = 'Resto del Perú');

INSERT INTO xqm_venta.zona_envio_cobertura (zona_envio_id, departamento_codigo)
SELECT z.zona_envio_id, '15'
FROM xqm_venta.zona_envio z
WHERE z.nombre = 'Lima Metropolitana'
  AND NOT EXISTS (
      SELECT 1 FROM xqm_venta.zona_envio_cobertura c
      WHERE c.zona_envio_id = z.zona_envio_id AND c.departamento_codigo = '15'
  );

INSERT INTO xqm_venta.tarifa_envio (zona_envio_id, metodo_envio_id, precio, tiempo_estimado_dias, activa)
SELECT z.zona_envio_id, m.metodo_envio_id, m.monto_base, m.tiempo_estimado_dias, true
FROM xqm_venta.zona_envio z
CROSS JOIN xqm_venta.metodo_envio m
WHERE z.nombre IN ('Lima Metropolitana', 'Resto del Perú')
  AND m.activo = true
  AND NOT EXISTS (
      SELECT 1 FROM xqm_venta.tarifa_envio t
      WHERE t.zona_envio_id = z.zona_envio_id AND t.metodo_envio_id = m.metodo_envio_id
  );

COMMIT;

SELECT 'zonas_envio listo' AS resultado;
