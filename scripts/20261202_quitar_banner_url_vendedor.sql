-- Quita la portada (banner) de la tienda del vendedor. Solo se usa el logo.

ALTER TABLE xqm_vendedor.vendedor
    DROP COLUMN IF EXISTS banner_url;
