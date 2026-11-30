-- Quita el reclamo de compra. El libro de reclamaciones (xqm_soporte.libro_reclamacion) se queda.

DROP TABLE IF EXISTS xqm_soporte.mensaje_reclamo CASCADE;
DROP TABLE IF EXISTS xqm_soporte.reclamo CASCADE;
