-- Textos de las páginas del pie. Si el administrador ya escribió contenido, no se pisa.
-- Cambios y devoluciones entra como página publicada del pie, igual que las demás.

UPDATE xqm_configuracion.pagina
SET contenido = $txt$Los productos físicos salen del taller que los vende. El envío es a todo el Perú por agencia y el flete se paga al recoger. Cuando la tienda despacha, en Mis compras ves la agencia y el código.

El plazo depende del taller y de tu destino. Muchas piezas se preparan al pedirlas, así que la fecha no es la misma para todos los pedidos.

Los patrones digitales no viajan por agencia. Después de confirmar el pago, el PDF llega al correo con el que compraste.$txt$,
    meta_titulo = 'Políticas de envío',
    meta_descripcion = 'Cómo se envían los productos físicos y cómo llega un patrón digital.',
    fecha_actualizacion = now()
WHERE slug = 'politicas-de-envio'
  AND (contenido IS NULL OR btrim(contenido) = '');

UPDATE xqm_configuracion.pagina
SET contenido = $txt$Artesanías es un marketplace de tiendas del Perú. Cada producto lo vende la tienda que lo publica. El precio que pagas es el de la variante que eliges.

El pedido queda confirmado cuando el pago se registra en Mercado Pago. Puedes pagar con tarjeta o con Yape. Si el pago no se completa, el pedido no sigue.

Los precios están en soles. Una oferta y un cupón no se suman sobre el mismo producto.

Puedes cancelar un pedido que todavía no fue enviado escribiendo a la tienda desde Mis compras.$txt$,
    meta_titulo = 'Términos y condiciones',
    meta_descripcion = 'Condiciones para comprar en el marketplace: precio, pago y cancelación.',
    fecha_actualizacion = now()
WHERE slug = 'terminos-y-condiciones'
  AND (contenido IS NULL OR btrim(contenido) = '');

UPDATE xqm_configuracion.pagina
SET contenido = $txt$Guardamos tu nombre, correo, teléfono y dirección para armar el pedido y para que la tienda pueda enviarlo. Si pides factura, también guardamos el RUC y la razón social.

El pago lo procesa Mercado Pago. No guardamos el número de tu tarjeta.

No vendemos tus datos. Los usamos para la compra, el envío y para responderte.$txt$,
    meta_titulo = 'Política de privacidad',
    meta_descripcion = 'Qué datos usamos para la compra y el envío, y quién procesa el pago.',
    fecha_actualizacion = now()
WHERE slug = 'politica-de-privacidad'
  AND (contenido IS NULL OR btrim(contenido) = '');

INSERT INTO xqm_configuracion.pagina (titulo, slug, contenido, meta_titulo, meta_descripcion, mostrar_footer, orden_footer, estado)
SELECT
    'Cambios y devoluciones',
    'cambios-y-devoluciones',
    $txt$Si el producto llegó con fallas o no es el que pediste, escribe dentro de los 7 días de haberlo recibido. Indica el número de pedido y adjunta fotos.

El producto debe estar sin uso. El cambio por otra variante depende del stock de la tienda. Si corresponde una devolución, el reembolso se hace por el mismo medio de pago.

También puedes dejar un reclamo en el Libro de Reclamaciones.$txt$,
    'Cambios y devoluciones',
    'Plazo y condiciones para cambiar o devolver un producto.',
    true,
    4,
    'publicada'
WHERE NOT EXISTS (
    SELECT 1 FROM xqm_configuracion.pagina WHERE slug = 'cambios-y-devoluciones'
);

SELECT titulo, slug, mostrar_footer, orden_footer, coalesce(length(contenido), 0) AS chars
FROM xqm_configuracion.pagina
ORDER BY orden_footer, titulo;
