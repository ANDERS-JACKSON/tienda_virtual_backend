-- El precio de venta está en variante_producto.precio.
-- precio_base del producto queda como el menor precio activo, solo para listados.

UPDATE xqm_catalogo.producto p
SET precio_base = v.menor
FROM (
    SELECT producto_id, MIN(precio) AS menor
    FROM xqm_catalogo.variante_producto
    WHERE activa = true AND precio > 0
    GROUP BY producto_id
) v
WHERE p.producto_id = v.producto_id
  AND p.precio_base IS DISTINCT FROM v.menor;

SELECT 'precio_base alineado al menor precio de variante.' AS resultado;
