-- Carrusel al nivel de Lovi: solo imagen, móvil, botones, estilo y alt.
-- Franjas: texto alternativo.

BEGIN;

ALTER TABLE xqm_configuracion.carrusel_inicio
    ADD COLUMN IF NOT EXISTS solo_imagen boolean NOT NULL DEFAULT false,
    ADD COLUMN IF NOT EXISTS imagen_movil_url varchar(500),
    ADD COLUMN IF NOT EXISTS texto_alt varchar(250),
    ADD COLUMN IF NOT EXISTS texto_boton_secundario varchar(80),
    ADD COLUMN IF NOT EXISTS enlace_secundario_url varchar(500),
    ADD COLUMN IF NOT EXISTS posicion_contenido varchar(20) NOT NULL DEFAULT 'centro',
    ADD COLUMN IF NOT EXISTS color_texto varchar(10) NOT NULL DEFAULT 'claro',
    ADD COLUMN IF NOT EXISTS mostrar_degradado boolean NOT NULL DEFAULT true;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_carrusel_posicion'
    ) THEN
        ALTER TABLE xqm_configuracion.carrusel_inicio
            ADD CONSTRAINT chk_carrusel_posicion
            CHECK (posicion_contenido IN ('izquierda', 'centro', 'derecha'));
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_carrusel_color_texto'
    ) THEN
        ALTER TABLE xqm_configuracion.carrusel_inicio
            ADD CONSTRAINT chk_carrusel_color_texto
            CHECK (color_texto IN ('claro', 'oscuro'));
    END IF;
END $$;

ALTER TABLE xqm_configuracion.franja_inicio
    ADD COLUMN IF NOT EXISTS texto_alt varchar(250);

COMMIT;

SELECT 'carrusel_lovi listo' AS resultado;
