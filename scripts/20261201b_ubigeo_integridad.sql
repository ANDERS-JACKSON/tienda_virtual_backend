-- =====================================================================
-- 20261201b · Integridad de ubigeo en zonas de envío y puntos de recojo
--   Antes: zona_envio_cobertura y punto_recojo guardaban códigos sin llave
--   foránea (podían quedar huérfanos si se editaba el catálogo de ubigeo).
--   Ahora: FK a departamento/provincia/distrito + jerarquía obligatoria.
-- Idempotente.
-- =====================================================================
BEGIN;

-- Punto de recojo principal sin ubigeo: Miraflores (Lima) en codificación RENIEC.
UPDATE xqm_venta.punto_recojo
SET ubigeo_departamento = '14', ubigeo_provincia = '1401', ubigeo_distrito = '140115',
    departamento = COALESCE(departamento, 'Lima'), provincia = COALESCE(provincia, 'Lima')
WHERE ubigeo_distrito IS NULL AND upper(distrito) = 'MIRAFLORES'
  AND EXISTS (SELECT 1 FROM xqm_seguridad.distrito WHERE distrito_id = '140115');

DO $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_cobertura_departamento') THEN
        ALTER TABLE xqm_venta.zona_envio_cobertura ADD CONSTRAINT fk_cobertura_departamento
            FOREIGN KEY (departamento_codigo) REFERENCES xqm_seguridad.departamento (departamento_id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_cobertura_provincia') THEN
        ALTER TABLE xqm_venta.zona_envio_cobertura ADD CONSTRAINT fk_cobertura_provincia
            FOREIGN KEY (provincia_codigo) REFERENCES xqm_seguridad.provincia (provincia_id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_cobertura_distrito') THEN
        ALTER TABLE xqm_venta.zona_envio_cobertura ADD CONSTRAINT fk_cobertura_distrito
            FOREIGN KEY (distrito_codigo) REFERENCES xqm_seguridad.distrito (distrito_id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'chk_cobertura_jerarquia') THEN
        ALTER TABLE xqm_venta.zona_envio_cobertura ADD CONSTRAINT chk_cobertura_jerarquia
            CHECK ((distrito_codigo IS NULL OR provincia_codigo IS NOT NULL)
               AND (provincia_codigo IS NULL OR departamento_codigo IS NOT NULL));
    END IF;

    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_punto_recojo_departamento') THEN
        ALTER TABLE xqm_venta.punto_recojo ADD CONSTRAINT fk_punto_recojo_departamento
            FOREIGN KEY (ubigeo_departamento) REFERENCES xqm_seguridad.departamento (departamento_id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_punto_recojo_provincia') THEN
        ALTER TABLE xqm_venta.punto_recojo ADD CONSTRAINT fk_punto_recojo_provincia
            FOREIGN KEY (ubigeo_provincia) REFERENCES xqm_seguridad.provincia (provincia_id) ON DELETE RESTRICT;
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_punto_recojo_distrito') THEN
        ALTER TABLE xqm_venta.punto_recojo ADD CONSTRAINT fk_punto_recojo_distrito
            FOREIGN KEY (ubigeo_distrito) REFERENCES xqm_seguridad.distrito (distrito_id) ON DELETE RESTRICT;
    END IF;
END $$;

COMMIT;
