-- =====================================================================
-- 20261202 · Integridad de montos (defensa en profundidad)
--   Si algún día el código tuviera un error, la base rechaza precios,
--   totales, comisiones o stocks imposibles (negativos, >100%, etc.).
-- Idempotente. Falla (y no aplica nada) si hay datos que ya violan una regla.
-- =====================================================================
BEGIN;

CREATE OR REPLACE FUNCTION pg_temp.agregar_check(tabla regclass, nombre text, expr text) RETURNS void AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = nombre AND conrelid = tabla) THEN
        EXECUTE format('ALTER TABLE %s ADD CONSTRAINT %I CHECK (%s)', tabla, nombre, expr);
    END IF;
END $$ LANGUAGE plpgsql;

-- Catálogo
SELECT pg_temp.agregar_check('xqm_catalogo.stock', 'chk_stock_reservada_no_negativa', 'cantidad_reservada >= 0');
SELECT pg_temp.agregar_check('xqm_catalogo.stock', 'chk_stock_umbral_no_negativo', 'umbral_stock_bajo >= 0');
SELECT pg_temp.agregar_check('xqm_catalogo.variante_producto', 'chk_variante_precio_positivo', 'precio > 0');
SELECT pg_temp.agregar_check('xqm_catalogo.producto', 'chk_producto_precio_base', 'precio_base IS NULL OR precio_base > 0');
SELECT pg_temp.agregar_check('xqm_catalogo.oferta', 'chk_oferta_porcentaje_rango',
    'porcentaje_descuento IS NULL OR (porcentaje_descuento > 0 AND porcentaje_descuento < 100)');
SELECT pg_temp.agregar_check('xqm_catalogo.oferta', 'chk_oferta_precio_positivo', 'precio_oferta IS NULL OR precio_oferta > 0');

-- Ventas
SELECT pg_temp.agregar_check('xqm_venta.orden', 'chk_orden_montos_no_negativos',
    'subtotal >= 0 AND total_envio >= 0 AND total_descuento >= 0 AND descuento_cupon >= 0 AND total >= 0');
SELECT pg_temp.agregar_check('xqm_venta.suborden', 'chk_suborden_montos_no_negativos',
    'subtotal >= 0 AND monto_envio >= 0 AND monto_comision >= 0 AND monto_vendedor >= 0');
SELECT pg_temp.agregar_check('xqm_venta.suborden', 'chk_suborden_comision_rango',
    'tasa_comision IS NULL OR (tasa_comision >= 0 AND tasa_comision <= 100)');
SELECT pg_temp.agregar_check('xqm_venta.suborden', 'chk_suborden_estado', 'estado BETWEEN 1 AND 6');
SELECT pg_temp.agregar_check('xqm_venta.item_orden', 'chk_item_orden_cantidad', 'cantidad > 0');
SELECT pg_temp.agregar_check('xqm_venta.item_orden', 'chk_item_orden_montos', 'precio_unitario >= 0 AND total_linea >= 0');
SELECT pg_temp.agregar_check('xqm_venta.tarifa_envio', 'chk_tarifa_precio', 'precio >= 0');
SELECT pg_temp.agregar_check('xqm_venta.metodo_envio', 'chk_metodo_envio_monto', 'monto_base >= 0');

-- Pagos y suscripciones
SELECT pg_temp.agregar_check('xqm_pago.transaccion', 'chk_transaccion_monto', 'monto >= 0');
SELECT pg_temp.agregar_check('xqm_pago.transaccion', 'chk_transaccion_estado', 'estado BETWEEN 1 AND 6');
SELECT pg_temp.agregar_check('xqm_vendedor.plan', 'chk_plan_precio', 'precio >= 0');
SELECT pg_temp.agregar_check('xqm_vendedor.plan', 'chk_plan_comision', 'tasa_comision >= 0 AND tasa_comision <= 100');
SELECT pg_temp.agregar_check('xqm_vendedor.plan', 'chk_plan_max_productos', 'max_productos IS NULL OR max_productos > 0');
SELECT pg_temp.agregar_check('xqm_pago.billetera', 'chk_billetera_saldos',
    'saldo_disponible >= 0 AND saldo_pendiente >= 0 AND total_ganado >= 0 AND total_retirado >= 0');
SELECT pg_temp.agregar_check('xqm_pago.retiro', 'chk_retiro_monto', 'monto > 0');

COMMIT;
