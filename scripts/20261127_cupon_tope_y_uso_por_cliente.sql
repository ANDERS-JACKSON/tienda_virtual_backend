-- Cupón de pedido: tope del porcentaje y usos por cliente.
-- Base: PostgreSQL, esquema xqm_venta. No borra cupones existentes.
-- Los cupones viejos quedan sin tope y sin límite por cliente (NULL = sin límite).

ALTER TABLE xqm_venta.cupon_pedido
    ADD COLUMN IF NOT EXISTS descuento_maximo numeric(10,2),
    ADD COLUMN IF NOT EXISTS limite_por_usuario integer;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_cupon_pedido_descuento_maximo'
    ) THEN
        ALTER TABLE xqm_venta.cupon_pedido
            ADD CONSTRAINT chk_cupon_pedido_descuento_maximo
            CHECK (descuento_maximo IS NULL OR descuento_maximo > 0);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_cupon_pedido_limite_usuario'
    ) THEN
        ALTER TABLE xqm_venta.cupon_pedido
            ADD CONSTRAINT chk_cupon_pedido_limite_usuario
            CHECK (limite_por_usuario IS NULL OR limite_por_usuario >= 1);
    END IF;
END $$;

SELECT 'cupon_pedido ahora tiene descuento_maximo y limite_por_usuario.' AS resultado;
