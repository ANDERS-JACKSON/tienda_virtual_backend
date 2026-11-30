-- Datos de prueba del marketplace.
-- Renueva el plan vencido, apaga categorías de prueba y deja piezas reales
-- para Lo más nuevo, Catálogo, Patrones, Tiendas, Colecciones, Ofertas y Outlet.

UPDATE xqm_vendedor.suscripcion
SET estado = 2,
    periodo_inicio = now(),
    periodo_fin = now() + interval '1 month'
WHERE vendedor_id = 2;

UPDATE xqm_vendedor.vendedor
SET estado = 2,
    vende_patrones = true,
    ubicacion_departamento = 'Lima',
    ubicacion_provincia = 'Lima',
    ubicacion_distrito = 'Miraflores'
WHERE vendedor_id = 2;

INSERT INTO xqm_seguridad.usuario_rol (usuario_id, rol_id)
SELECT u.usuario_id, 3
FROM xqm_seguridad.usuario u
WHERE u.usuario_id IN (
    'eabce394-a30d-41f2-af01-5a71fdb2a23a',
    'f5d72c44-b039-49e9-9b36-bbb1219014c8'
)
AND NOT EXISTS (
    SELECT 1 FROM xqm_seguridad.usuario_rol r
    WHERE r.usuario_id = u.usuario_id AND r.rol_id = 3
);

INSERT INTO xqm_vendedor.vendedor (
    usuario_id, nombre_tienda, slug_tienda, biografia, estado, vende_patrones,
    ubicacion_departamento, ubicacion_provincia, ubicacion_distrito
)
SELECT
    'eabce394-a30d-41f2-af01-5a71fdb2a23a',
    'Taller Quilla',
    'taller-quilla',
    'Cerámica pintada a mano en Cusco. Cada pieza sale del torno del taller y se hornea en el mismo local.',
    2, false, 'Cusco', 'Cusco', 'Cusco'
WHERE NOT EXISTS (
    SELECT 1 FROM xqm_vendedor.vendedor WHERE slug_tienda = 'taller-quilla'
);

INSERT INTO xqm_vendedor.vendedor (
    usuario_id, nombre_tienda, slug_tienda, biografia, estado, vende_patrones,
    ubicacion_departamento, ubicacion_provincia, ubicacion_distrito
)
SELECT
    'f5d72c44-b039-49e9-9b36-bbb1219014c8',
    'Hilos del Valle',
    'hilos-del-valle',
    'Textiles andinos tejidos en telar de cintura. Trabajamos lana de oveja y alpaca de la sierra.',
    2, false, 'Ayacucho', 'Huamanga', 'Ayacucho'
WHERE NOT EXISTS (
    SELECT 1 FROM xqm_vendedor.vendedor WHERE slug_tienda = 'hilos-del-valle'
);

INSERT INTO xqm_vendedor.suscripcion (vendedor_id, plan_id, estado, meses_gratis_otorgados, periodo_inicio, periodo_fin)
SELECT v.vendedor_id, 2, 2, 0, now(), now() + interval '1 month'
FROM xqm_vendedor.vendedor v
WHERE v.slug_tienda IN ('taller-quilla', 'hilos-del-valle')
AND NOT EXISTS (
    SELECT 1 FROM xqm_vendedor.suscripcion s
    WHERE s.vendedor_id = v.vendedor_id AND s.estado = 2 AND s.periodo_fin > now()
);

UPDATE xqm_catalogo.categoria
SET activa = false
WHERE categoria_id IN (13, 14, 15)
  AND NOT EXISTS (
      SELECT 1 FROM xqm_catalogo.producto p WHERE p.categoria_id = categoria.categoria_id
  );

UPDATE xqm_catalogo.producto SET
    nombre = 'Manta de alpaca tejida a mano',
    slug = 'manta-de-alpaca-tejida-a-mano',
    descripcion_corta = 'Manta suave de alpaca, tejida a mano.',
    descripcion = 'Tejida en telar por el taller. Abriga sin peso y el borde lleva el remate a crochet.',
    categoria_id = 8,
    precio_base = 180,
    material = 'Alpaca',
    dimensiones = '120 × 160 cm',
    tipo = 1,
    estado = 2,
    fecha_publicacion = now() - interval '3 days'
WHERE producto_id = 1;

UPDATE xqm_catalogo.variante_producto
SET nombre = 'Única', precio = 180, activa = true
WHERE producto_id = 1;

UPDATE xqm_catalogo.producto SET
    nombre = 'Aretes de filigrana de plata',
    slug = 'aretes-de-filigrana-de-plata',
    descripcion_corta = 'Par de aretes de plata trabajados en filigrana.',
    descripcion = 'Pieza pequeña de plata 925. El dibujo se suelda a mano y el cierre es de mariposa.',
    categoria_id = 3,
    precio_base = 150,
    material = 'Plata 925',
    dimensiones = '3 cm',
    tipo = 1,
    estado = 2,
    fecha_publicacion = now() - interval '6 days'
WHERE producto_id = 2;

UPDATE xqm_catalogo.variante_producto
SET nombre = 'Única', precio = 150, activa = true
WHERE producto_id = 2;

UPDATE xqm_catalogo.producto SET
    nombre = 'Patrón amigurumi oso andino',
    slug = 'patron-amigurumi-oso-andino',
    descripcion_corta = 'PDF con el paso a paso del oso a crochet.',
    descripcion = 'Incluye materiales, puntos y el armado. El archivo llega al correo después del pago.',
    categoria_id = 5,
    precio_base = 45,
    material = null,
    dimensiones = null,
    tipo = 2,
    estado = 2,
    fecha_publicacion = now() - interval '4 days'
WHERE producto_id = 3;

UPDATE xqm_catalogo.variante_producto
SET nombre = 'Digital', precio = 45, activa = true
WHERE producto_id = 3;

UPDATE xqm_catalogo.oferta SET
    producto_id = 2,
    nombre = 'Temporada de talleres',
    porcentaje_descuento = 30,
    precio_oferta = 105,
    activa = true,
    alcance = 'producto',
    fecha_inicio = now() - interval '1 day',
    fecha_fin = now() + interval '45 days'
WHERE oferta_id = 2;

INSERT INTO xqm_catalogo.producto (
    vendedor_id, categoria_id, nombre, slug, descripcion_corta, descripcion,
    material, dimensiones, tiene_variantes, precio_base, estado, tipo, fecha_publicacion
)
SELECT v.vendedor_id, d.categoria_id, d.nombre, d.slug, d.corta, d.larga,
       d.material, d.medidas, false, d.precio, 2, d.tipo, now() - (d.dias::text || ' days')::interval
FROM xqm_vendedor.vendedor v
JOIN (VALUES
    ('yorvin-style', 9, 'Chullo de lana de alpaca', 'chullo-de-lana-de-alpaca',
     'Chullo tejido con orejeras.', 'Tejido a palillos en lana de alpaca. Talla adulto.',
     'Alpaca', 'Talla adulto', 95.00, 1, 1),
    ('yorvin-style', 10, 'Bolso tejido a crochet', 'bolso-tejido-a-crochet',
     'Bolso de hilo de algodón con asa.', 'Tejido a crochet, forro de tela y cierre.',
     'Algodón', '28 × 24 cm', 120.00, 1, 8),
    ('yorvin-style', 5, 'Patrón chalina fácil', 'patron-chalina-facil',
     'PDF para tejer una chalina en un fin de semana.', 'Nivel inicial. El PDF llega al correo.',
     NULL, NULL, 28.00, 2, 1),
    ('taller-quilla', 2, 'Bowl de cerámica de Chulucanas', 'bowl-de-ceramica-de-chulucanas',
     'Bowl pintado a mano, apto para mesa.', 'Barro cocido y pintado en el taller. No va al horno.',
     'Barro', '18 cm de diámetro', 85.00, 1, 2),
    ('taller-quilla', 2, 'Jarrón pequeño pintado a mano', 'jarron-pequeno-pintado-a-mano',
     'Jarrón de mesa con motivos cusqueños.', 'Pieza única de torno. El dibujo no se repite.',
     'Barro', '22 cm de alto', 160.00, 1, 10),
    ('hilos-del-valle', 4, 'Camino de mesa andino', 'camino-de-mesa-andino',
     'Camino tejido en telar de cintura.', 'Lana de oveja teñida con tintes de la zona.',
     'Lana de oveja', '140 × 40 cm', 140.00, 1, 5),
    ('hilos-del-valle', 7, 'Chalina de baby alpaca', 'chalina-de-baby-alpaca',
     'Chalina liviana para el día.', 'Tejido suelto, se puede lavar a mano con agua fría.',
     'Baby alpaca', '170 × 35 cm', 210.00, 1, 12)
) AS d(tienda, categoria_id, nombre, slug, corta, larga, material, medidas, precio, tipo, dias)
  ON d.tienda = v.slug_tienda
WHERE NOT EXISTS (
    SELECT 1 FROM xqm_catalogo.producto p WHERE p.slug = d.slug
);

INSERT INTO xqm_catalogo.variante_producto (producto_id, nombre, precio, activa)
SELECT p.producto_id,
       CASE WHEN p.tipo = 2 THEN 'Digital' ELSE 'Única' END,
       p.precio_base,
       true
FROM xqm_catalogo.producto p
WHERE p.slug IN (
    'chullo-de-lana-de-alpaca',
    'bolso-tejido-a-crochet',
    'patron-chalina-facil',
    'bowl-de-ceramica-de-chulucanas',
    'jarron-pequeno-pintado-a-mano',
    'camino-de-mesa-andino',
    'chalina-de-baby-alpaca'
)
AND NOT EXISTS (
    SELECT 1 FROM xqm_catalogo.variante_producto v WHERE v.producto_id = p.producto_id
);

INSERT INTO xqm_catalogo.stock (variante_id, cantidad_disponible, cantidad_reservada, umbral_stock_bajo)
SELECT v.variante_id, 12, 0, 2
FROM xqm_catalogo.variante_producto v
JOIN xqm_catalogo.producto p ON p.producto_id = v.producto_id
WHERE p.slug IN (
    'chullo-de-lana-de-alpaca',
    'bolso-tejido-a-crochet',
    'patron-chalina-facil',
    'bowl-de-ceramica-de-chulucanas',
    'jarron-pequeno-pintado-a-mano',
    'camino-de-mesa-andino',
    'chalina-de-baby-alpaca'
)
AND NOT EXISTS (
    SELECT 1 FROM xqm_catalogo.stock s WHERE s.variante_id = v.variante_id
);

INSERT INTO xqm_catalogo.oferta (
    producto_id, nombre, porcentaje_descuento, precio_oferta, fecha_inicio, fecha_fin, activa, alcance
)
SELECT p.producto_id, o.nombre, o.porcentaje, round(p.precio_base * (1 - o.porcentaje / 100), 2),
       now() - interval '1 day', now() + interval '40 days', true, 'producto'
FROM (VALUES
    ('chullo-de-lana-de-alpaca', 'Outlet de invierno', 55.00),
    ('bolso-tejido-a-crochet', 'Oferta del taller', 20.00),
    ('jarron-pequeno-pintado-a-mano', 'Pieza de la semana', 25.00),
    ('camino-de-mesa-andino', 'Outlet de telar', 60.00)
) AS o(slug, nombre, porcentaje)
JOIN xqm_catalogo.producto p ON p.slug = o.slug
WHERE NOT EXISTS (
    SELECT 1 FROM xqm_catalogo.oferta f
    WHERE f.producto_id = p.producto_id AND f.activa = true AND f.fecha_fin > now()
);

INSERT INTO xqm_catalogo.producto_destacado (producto_id, orden)
SELECT p.producto_id, d.orden
FROM (VALUES
    ('manta-de-alpaca-tejida-a-mano', 1),
    ('bowl-de-ceramica-de-chulucanas', 2),
    ('chalina-de-baby-alpaca', 3)
) AS d(slug, orden)
JOIN xqm_catalogo.producto p ON p.slug = d.slug
WHERE NOT EXISTS (
    SELECT 1 FROM xqm_catalogo.producto_destacado x WHERE x.producto_id = p.producto_id
);

SELECT 'demo listo' AS resultado;
