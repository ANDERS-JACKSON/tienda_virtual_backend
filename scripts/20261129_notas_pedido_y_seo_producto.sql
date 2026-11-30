-- Nota del pedido y SEO del producto (meta título / meta descripción).
BEGIN;

ALTER TABLE xqm_venta.orden
    ADD COLUMN IF NOT EXISTS notas varchar(1000);

ALTER TABLE xqm_catalogo.producto
    ADD COLUMN IF NOT EXISTS meta_titulo varchar(160);

ALTER TABLE xqm_catalogo.producto
    ADD COLUMN IF NOT EXISTS meta_descripcion varchar(300);

COMMIT;
