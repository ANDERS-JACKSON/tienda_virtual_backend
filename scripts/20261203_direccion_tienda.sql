-- Dirección exacta de la tienda (además del distrito) y referencia opcional.
-- Solo agrega columnas que aceptan NULL: no modifica datos existentes. Se puede ejecutar más de una vez.

ALTER TABLE xqm_vendedor.vendedor
    ADD COLUMN IF NOT EXISTS direccion varchar(200),
    ADD COLUMN IF NOT EXISTS referencia_direccion varchar(150);

COMMENT ON COLUMN xqm_vendedor.vendedor.direccion IS 'Dirección exacta de la tienda (calle, número). La ven sus compradores.';
COMMENT ON COLUMN xqm_vendedor.vendedor.referencia_direccion IS 'Referencia opcional para llegar.';
