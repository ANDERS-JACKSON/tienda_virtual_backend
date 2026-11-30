-- Entrega del pedido: envío a domicilio o retiro en punto, como Lovi.
-- Idempotente. No borra métodos históricos (Shalom sigue para domicilio).

BEGIN;

CREATE TABLE IF NOT EXISTS xqm_venta.punto_recojo (
    punto_recojo_id     serial PRIMARY KEY,
    nombre              varchar(150) NOT NULL,
    ubigeo_departamento char(2),
    ubigeo_provincia    char(4),
    ubigeo_distrito     char(6),
    departamento        varchar(100),
    provincia           varchar(100),
    distrito            varchar(100),
    direccion           varchar(300) NOT NULL,
    referencia          varchar(300),
    horario             varchar(200),
    telefono            varchar(20),
    url_mapa            varchar(500),
    activo              boolean NOT NULL DEFAULT true,
    orden               integer NOT NULL DEFAULT 0,
    fecha_creacion      timestamptz NOT NULL DEFAULT now(),
    fecha_actualizacion timestamptz NOT NULL DEFAULT now()
);

CREATE INDEX IF NOT EXISTS idx_punto_recojo_activo
    ON xqm_venta.punto_recojo (activo);

ALTER TABLE xqm_venta.orden
    ADD COLUMN IF NOT EXISTS modalidad_entrega varchar(20) NOT NULL DEFAULT 'domicilio',
    ADD COLUMN IF NOT EXISTS punto_recojo_id integer,
    ADD COLUMN IF NOT EXISTS punto_recojo_nombre varchar(150),
    ADD COLUMN IF NOT EXISTS punto_recojo_direccion varchar(400),
    ADD COLUMN IF NOT EXISTS punto_recojo_horario varchar(200),
    ADD COLUMN IF NOT EXISTS horario_recojo_nota varchar(200);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'fk_orden_punto_recojo'
    ) THEN
        ALTER TABLE xqm_venta.orden
            ADD CONSTRAINT fk_orden_punto_recojo
            FOREIGN KEY (punto_recojo_id)
            REFERENCES xqm_venta.punto_recojo (punto_recojo_id)
            ON DELETE SET NULL;
    END IF;
END $$;

CREATE INDEX IF NOT EXISTS idx_orden_modalidad_entrega
    ON xqm_venta.orden (modalidad_entrega);

INSERT INTO xqm_venta.punto_recojo (
    nombre, departamento, provincia, distrito, direccion, horario, telefono, activo, orden
)
SELECT
    'Artesanías — Punto principal',
    'Lima',
    'Lima',
    'Miraflores',
    'Av. Larco 345, Miraflores',
    'Lunes a sábado de 9:00 a. m. a 7:00 p. m.',
    '921485698',
    true,
    1
WHERE NOT EXISTS (SELECT 1 FROM xqm_venta.punto_recojo);

UPDATE xqm_configuracion.pagina
SET contenido = replace(
    contenido,
    'El envío es a todo el Perú por agencia y el flete se paga al recoger. Cuando la tienda despacha, en Mis compras ves la agencia y el código.',
    'Puedes pedir envío a domicilio (el flete se paga en la agencia al recoger) o retiro en un punto, que es gratis. En Mis compras ves la dirección o el punto; si va por agencia, también el código.'
)
WHERE slug = 'politicas-de-envio'
  AND contenido LIKE '%por agencia y el flete se paga al recoger%';

UPDATE xqm_configuracion.pregunta_frecuente
SET respuesta = 'Puedes elegir envío a domicilio (el flete se paga en la agencia al recoger) o retiro en un punto, que es gratis. En el pedido verás la dirección o el punto.'
WHERE pregunta = '¿Cómo recibo un producto físico?'
  AND respuesta LIKE '%La tienda lo envía por agencia%';

COMMIT;
