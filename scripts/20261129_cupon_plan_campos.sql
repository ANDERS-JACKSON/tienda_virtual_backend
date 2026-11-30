-- Cupón de plan (xqm_vendedor.cupon): mismos campos útiles que el cupón de pedido.
-- Descripción, fecha de inicio, tope del porcentaje y usos por vendedor.
-- En la primera aplicación, los cupones existentes quedan con 1 uso por vendedor.

ALTER TABLE xqm_vendedor.cupon
    ADD COLUMN IF NOT EXISTS descripcion varchar(200),
    ADD COLUMN IF NOT EXISTS fecha_inicio timestamptz,
    ADD COLUMN IF NOT EXISTS descuento_maximo numeric(10,2),
    ADD COLUMN IF NOT EXISTS limite_por_usuario integer;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_cupon_plan_descuento_maximo'
    ) THEN
        ALTER TABLE xqm_vendedor.cupon
            ADD CONSTRAINT chk_cupon_plan_descuento_maximo
            CHECK (descuento_maximo IS NULL OR descuento_maximo > 0);
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_cupon_plan_limite_usuario'
    ) THEN
        UPDATE xqm_vendedor.cupon
        SET limite_por_usuario = 1
        WHERE limite_por_usuario IS NULL;

        ALTER TABLE xqm_vendedor.cupon
            ADD CONSTRAINT chk_cupon_plan_limite_usuario
            CHECK (limite_por_usuario IS NULL OR limite_por_usuario >= 1);
    END IF;
END $$;

SELECT 'cupon de plan ahora tiene descripcion, fecha_inicio, descuento_maximo y limite_por_usuario.' AS resultado;
