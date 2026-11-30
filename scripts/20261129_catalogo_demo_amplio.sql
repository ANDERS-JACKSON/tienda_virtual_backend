-- Más categorías, piezas y colecciones para probar filtros y la carga de a 12.
-- Idempotente: no duplica slugs ni vínculos.

BEGIN;

INSERT INTO xqm_catalogo.categoria (
    categoria_padre_id, nombre, slug, descripcion, orden, activa, mostrar_en_menu, nivel,
    meta_titulo, meta_descripcion)
SELECT p.categoria_id, v.nombre, v.slug, v.descripcion, v.orden, true, true, 2, v.meta_titulo, v.meta_descripcion
FROM (VALUES
    ('ceramica', 'Jarras', 'jarras', 'Jarras y floreros de cerámica.', 3, 'Jarras de cerámica', 'Jarras y floreros pintados a mano.'),
    ('joyeria-artesanal', 'Pulseras', 'pulseras', 'Pulseras de plata e hilo.', 3, 'Pulseras artesanales', 'Pulseras hechas a mano.')
) AS v(padre, nombre, slug, descripcion, orden, meta_titulo, meta_descripcion)
JOIN xqm_catalogo.categoria p ON p.slug = v.padre
WHERE NOT EXISTS (SELECT 1 FROM xqm_catalogo.categoria c WHERE c.slug = v.slug);

WITH RECURSIVE rama AS (
    SELECT categoria_id, slug::varchar(400) AS ruta, 1 AS nivel
    FROM xqm_catalogo.categoria
    WHERE categoria_padre_id IS NULL
    UNION ALL
    SELECT c.categoria_id, (rama.ruta || '/' || c.slug)::varchar(400), rama.nivel + 1
    FROM xqm_catalogo.categoria c
    JOIN rama ON c.categoria_padre_id = rama.categoria_id
)
UPDATE xqm_catalogo.categoria c
SET ruta = rama.ruta, nivel = rama.nivel
FROM rama
WHERE c.categoria_id = rama.categoria_id
  AND (c.ruta IS DISTINCT FROM rama.ruta OR c.nivel IS DISTINCT FROM rama.nivel);

DO $seed$
DECLARE
    fila record;
    pid int;
    vid int;
    n int := 0;
    precio numeric(10,2);
    vend int;
    oferta int;
    img text;
    imgs text[];
    corta text;
BEGIN
    FOR fila IN
        SELECT * FROM (VALUES
            ('vasijas', 1, 'ceramica', 'demo-vasija-quinua', 'Vasija de Quinua pintada'),
            ('vasijas', 1, 'ceramica', 'demo-cantaro-chulucanas', 'Cántaro de Chulucanas'),
            ('vasijas', 1, 'ceramica', 'demo-vasija-negro-humo', 'Vasija negro humo de Ayacucho'),
            ('vasijas', 1, 'ceramica', 'demo-florero-pucara', 'Florero de cerámica de Pucará'),
            ('vasijas', 1, 'ceramica', 'demo-vasija-miniatura', 'Vasija miniatura de arcilla'),
            ('vasijas', 1, 'ceramica', 'demo-cantaro-quinua', 'Cántaro con asa de Quinua'),
            ('vasijas', 1, 'ceramica', 'demo-vasija-cusco', 'Vasija vidriada de Cusco'),
            ('vasijas', 1, 'ceramica', 'demo-tinaja-barro', 'Tinaja pequeña de barro'),
            ('vasijas', 1, 'ceramica', 'demo-vasija-ceremonial', 'Vasija ceremonial de Chulucanas'),
            ('vasijas', 1, 'ceramica', 'demo-jarron-arcilla-roja', 'Jarrón alto de arcilla roja'),
            ('vasijas', 1, 'ceramica', 'demo-vasija-mate', 'Vasija mate de taller'),
            ('vasijas', 1, 'ceramica', 'demo-cantaro-ayacucho', 'Cántaro festivo de Ayacucho'),
            ('vasijas', 1, 'ceramica', 'demo-vasija-engobe', 'Vasija de barro con engobe'),
            ('vasijas', 1, 'ceramica', 'demo-ceramica-huancayo', 'Pieza de cerámica de Huancayo'),
            ('platos-y-bowls', 1, 'ceramica', 'demo-bowl-greda', 'Bowl de greda de Chulucanas'),
            ('platos-y-bowls', 1, 'ceramica', 'demo-plato-hondo-quinua', 'Plato hondo de Quinua'),
            ('platos-y-bowls', 1, 'ceramica', 'demo-bowl-cusco', 'Bowl esmaltado de Cusco'),
            ('platos-y-bowls', 1, 'ceramica', 'demo-plato-arcilla', 'Plato llano de arcilla'),
            ('platos-y-bowls', 1, 'ceramica', 'demo-bowl-sopa', 'Bowl para sopa de Ayacucho'),
            ('platos-y-bowls', 1, 'ceramica', 'demo-set-bowls', 'Set de bowls pequeños'),
            ('platos-y-bowls', 1, 'ceramica', 'demo-plato-negro', 'Plato de cerámica negra'),
            ('platos-y-bowls', 1, 'ceramica', 'demo-bowl-borde', 'Bowl con borde pintado'),
            ('jarras', 1, 'ceramica', 'demo-jarra-quinua', 'Jarra de barro de Quinua'),
            ('jarras', 1, 'ceramica', 'demo-jarra-chulucanas', 'Jarra vidriada de Chulucanas'),
            ('jarras', 1, 'ceramica', 'demo-florero-alto', 'Florero alto de arcilla'),
            ('jarras', 1, 'ceramica', 'demo-jarra-pucara', 'Jarra con pico de Pucará'),
            ('jarras', 1, 'ceramica', 'demo-jarron-mesa', 'Jarrón de mesa de Cusco'),
            ('jarras', 1, 'ceramica', 'demo-jarra-taller', 'Jarra pequeña de taller'),
            ('caminos-de-mesa', 1, 'textil', 'demo-camino-telar', 'Camino de mesa de telar'),
            ('caminos-de-mesa', 1, 'textil', 'demo-camino-andino', 'Camino andino de lana'),
            ('caminos-de-mesa', 1, 'textil', 'demo-camino-rayas', 'Camino de mesa a rayas'),
            ('caminos-de-mesa', 1, 'textil', 'demo-camino-consola', 'Camino corto para consola'),
            ('caminos-de-mesa', 1, 'textil', 'demo-camino-alpaca', 'Camino de alpaca cruda'),
            ('caminos-de-mesa', 1, 'textil', 'demo-camino-bordado', 'Camino bordado de Ayacucho'),
            ('manteleria', 1, 'textil', 'demo-mantel-individual', 'Mantel individual de telar'),
            ('manteleria', 1, 'textil', 'demo-individuales-andinos', 'Juego de individuales andinos'),
            ('manteleria', 1, 'textil', 'demo-mantel-cuadrado', 'Mantel de mesa cuadrado'),
            ('manteleria', 1, 'textil', 'demo-individual-algodon', 'Individual de algodón tejido'),
            ('manteleria', 1, 'textil', 'demo-mantel-redondo', 'Mantel redondo de lana'),
            ('manteleria', 1, 'textil', 'demo-servilleta-telar', 'Servilleta de telar'),
            ('aretes', 1, 'joya', 'demo-aretes-calados', 'Aretes de plata calada'),
            ('aretes', 1, 'joya', 'demo-aretes-filigrana-mediana', 'Aretes de filigrana mediana'),
            ('aretes', 1, 'joya', 'demo-aretes-semilla', 'Aretes de semilla y plata'),
            ('aretes', 1, 'joya', 'demo-aretes-largos', 'Aretes largos de taller'),
            ('aretes', 1, 'joya', 'demo-aretes-mate', 'Aretes de plata mate'),
            ('aretes', 1, 'joya', 'demo-aretes-pequenos', 'Aretes pequeños de filigrana'),
            ('collares', 1, 'joya', 'demo-collar-andino', 'Collar de plata andino'),
            ('collares', 1, 'joya', 'demo-gargantilla-filigrana', 'Gargantilla de filigrana'),
            ('collares', 1, 'joya', 'demo-collar-cuentas', 'Collar de cuentas de cerámica'),
            ('collares', 1, 'joya', 'demo-collar-corto', 'Collar corto de plata'),
            ('collares', 1, 'joya', 'demo-collar-chakana', 'Collar de chakana'),
            ('collares', 1, 'joya', 'demo-gargantilla-taller', 'Gargantilla de taller'),
            ('pulseras', 1, 'joya', 'demo-pulsera-tejida', 'Pulsera de plata tejida'),
            ('pulseras', 1, 'joya', 'demo-pulsera-hilo', 'Pulsera de hilo y plata'),
            ('pulseras', 1, 'joya', 'demo-pulsera-ancha', 'Pulsera ancha de filigrana'),
            ('pulseras', 1, 'joya', 'demo-pulsera-delgada', 'Pulsera delgada de plata'),
            ('pulseras', 1, 'joya', 'demo-pulsera-cuentas', 'Pulsera de cuentas andinas'),
            ('chompas', 1, 'tejido', 'demo-chompa-natural', 'Chompa de alpaca natural'),
            ('chompas', 1, 'tejido', 'demo-chompa-corta', 'Chompa corta a crochet'),
            ('chompas', 1, 'tejido', 'demo-chompa-altura', 'Chompa de lana de altura'),
            ('chompas', 1, 'tejido', 'demo-chompa-abierta', 'Chompa abierta de baby alpaca'),
            ('chalinas', 1, 'tejido', 'demo-chalina-larga', 'Chalina larga de alpaca'),
            ('chalinas', 1, 'tejido', 'demo-chalina-calada', 'Chalina calada a crochet'),
            ('mantas', 1, 'tejido', 'demo-manta-ayacucho', 'Manta de telar de Ayacucho'),
            ('mantas', 1, 'tejido', 'demo-manta-liviana', 'Manta liviana de alpaca'),
            ('mantas', 1, 'tejido', 'demo-manta-cruda', 'Manta de lana cruda'),
            ('gorros', 1, 'tejido', 'demo-gorro-alpaca', 'Gorro de alpaca'),
            ('gorros', 1, 'tejido', 'demo-chullo-calado', 'Chullo calado'),
            ('gorros', 1, 'tejido', 'demo-boina-lana', 'Boina de lana tejida'),
            ('bolsos', 1, 'tejido', 'demo-bolso-natural', 'Bolso de crochet natural'),
            ('bolsos', 1, 'tejido', 'demo-bolso-hilo', 'Bolso pequeño de hilo'),
            ('bolsos', 1, 'tejido', 'demo-cartera-tejida', 'Cartera tejida de alpaca'),
            ('amigurumi', 1, 'tejido', 'demo-oso-crochet', 'Oso andino de crochet'),
            ('amigurumi', 1, 'tejido', 'demo-llama-crochet', 'Llama de crochet'),
            ('amigurumi', 1, 'tejido', 'demo-alpaca-tejida', 'Alpaca pequeña tejida'),
            ('amigurumi', 1, 'tejido', 'demo-zorro-lana', 'Zorro de lana'),
            ('patrones-de-crochet', 2, 'patron', 'demo-patron-oso', 'Patrón de oso andino en PDF'),
            ('patrones-de-crochet', 2, 'patron', 'demo-patron-llama', 'Patrón de llama a crochet'),
            ('patrones-de-crochet', 2, 'patron', 'demo-patron-bolso', 'Patrón de bolso básico'),
            ('patrones-de-crochet', 2, 'patron', 'demo-patron-manta', 'Patrón de manta fácil'),
            ('patrones-de-crochet', 2, 'patron', 'demo-patron-chullo', 'Patrón de chullo'),
            ('patrones-de-crochet', 2, 'patron', 'demo-patron-alpaca', 'Patrón de amigurumi alpaca'),
            ('patrones-de-crochet', 2, 'patron', 'demo-patron-camino', 'Patrón de camino de mesa'),
            ('patrones-de-crochet', 2, 'patron', 'demo-patron-chalina-calada', 'Patrón de chalina calada'),
            ('patrones-de-tejido', 2, 'patron', 'demo-patron-chalina-agujas', 'Patrón de chalina en dos agujas'),
            ('patrones-de-tejido', 2, 'patron', 'demo-patron-chompa', 'Patrón de chompa básica'),
            ('patrones-de-tejido', 2, 'patron', 'demo-patron-gorro', 'Patrón de gorro de alpaca'),
            ('patrones-de-tejido', 2, 'patron', 'demo-patron-manta-telar', 'Patrón de manta en telar'),
            ('patrones-de-tejido', 2, 'patron', 'demo-patron-bufanda', 'Patrón de bufanda fácil'),
            ('patrones-de-tejido', 2, 'patron', 'demo-patron-individual', 'Patrón de individual tejido')
        ) AS t(categoria, tipo, familia, slug, nombre)
    LOOP
        n := n + 1;
        IF EXISTS (SELECT 1 FROM xqm_catalogo.producto WHERE slug = fila.slug) THEN
            CONTINUE;
        END IF;

        IF fila.tipo = 2 THEN
            precio := (ARRAY[22, 28, 35, 42, 48, 55])[1 + ((n - 1) % 6)];
            oferta := NULL;
        ELSE
            precio := (ARRAY[78, 95, 120, 145, 168, 190, 230, 260, 310, 360, 420, 480, 89, 150])[1 + ((n - 1) % 14)];
            oferta := CASE WHEN n % 11 = 0 THEN 55 WHEN n % 4 = 0 THEN 25 ELSE NULL END;
        END IF;
        vend := (ARRAY[2, 3, 4])[1 + ((n - 1) % 3)];
        imgs := CASE fila.familia
            WHEN 'ceramica' THEN ARRAY[
                'https://images.unsplash.com/photo-1610701596007-11502861dcfa?auto=format&fit=crop&w=900&q=70',
                'https://images.unsplash.com/photo-1578749556568-bc2c40e68b61?auto=format&fit=crop&w=900&q=70',
                'https://images.unsplash.com/photo-1565193566173-7a0ee3dbe261?auto=format&fit=crop&w=900&q=70']
            WHEN 'textil' THEN ARRAY[
                'https://images.unsplash.com/photo-1528459801416-a9e53bbf4e17?auto=format&fit=crop&w=900&q=70',
                'https://images.unsplash.com/photo-1601924994987-69e26d50dc26?auto=format&fit=crop&w=900&q=70']
            WHEN 'joya' THEN ARRAY[
                'https://images.unsplash.com/photo-1535632066927-ab7c9ab60908?auto=format&fit=crop&w=900&q=70',
                'https://images.unsplash.com/photo-1599643478518-a784e5dc4c8f?auto=format&fit=crop&w=900&q=70']
            WHEN 'patron' THEN ARRAY[
                'https://images.unsplash.com/photo-1512436991641-6745cdb1723f?auto=format&fit=crop&w=900&q=70']
            ELSE ARRAY[
                'https://images.unsplash.com/photo-1612208695882-02f2322b7fee?auto=format&fit=crop&w=900&q=70',
                'https://images.unsplash.com/photo-1584992236310-6edddc08acff?auto=format&fit=crop&w=900&q=70']
        END;
        img := imgs[1 + ((n - 1) % array_length(imgs, 1))];
        corta := left(fila.nombre || ' hecha a mano en un taller del Perú.', 150);

        INSERT INTO xqm_catalogo.producto (
            vendedor_id, categoria_id, nombre, slug, descripcion, descripcion_corta, material,
            tiene_variantes, precio_base, dias_elaboracion, estado, tipo, vistas, ventas,
            calificacion_promedio, total_resenas, fecha_publicacion, meta_titulo, meta_descripcion)
        SELECT vend, c.categoria_id, fila.nombre, fila.slug,
            CASE WHEN fila.tipo = 2
                THEN fila.nombre || '. Patrón en PDF, con instrucciones para tejerlo en casa.'
                ELSE fila.nombre || '. Pieza hecha a mano, lista para regalar o para la casa.'
            END,
            corta,
            CASE fila.familia
                WHEN 'ceramica' THEN 'Arcilla'
                WHEN 'textil' THEN 'Lana y algodón'
                WHEN 'joya' THEN 'Plata'
                WHEN 'patron' THEN 'PDF'
                ELSE 'Lana de alpaca'
            END,
            false, precio,
            CASE WHEN fila.tipo = 2 THEN NULL ELSE 5 END,
            2, fila.tipo, 0, (n % 7), 0, 0,
            now() - ((n % 40) || ' days')::interval,
            left(fila.nombre, 160),
            left(corta, 300)
        FROM xqm_catalogo.categoria c
        WHERE c.slug = fila.categoria
        RETURNING producto_id INTO pid;

        IF pid IS NULL THEN
            CONTINUE;
        END IF;

        INSERT INTO xqm_catalogo.variante_producto (producto_id, sku, nombre, precio, peso_gramos, activa)
        VALUES (
            pid,
            'DEMO-' || pid,
            CASE WHEN fila.tipo = 2 THEN 'Digital' ELSE 'Única' END,
            precio,
            CASE WHEN fila.tipo = 2 THEN NULL ELSE 280 END,
            true)
        RETURNING variante_id INTO vid;

        INSERT INTO xqm_catalogo.stock (variante_id, cantidad_disponible, cantidad_reservada, umbral_stock_bajo)
        VALUES (vid, CASE WHEN fila.tipo = 2 THEN 999 ELSE 18 END, 0, 2);

        INSERT INTO xqm_catalogo.imagen_producto (producto_id, url, texto_alt, orden, es_principal)
        VALUES (pid, img, fila.nombre, 0, true);

        IF oferta IS NOT NULL THEN
            INSERT INTO xqm_catalogo.oferta (
                producto_id, nombre, porcentaje_descuento, fecha_inicio, fecha_fin, activa, alcance)
            VALUES (
                pid,
                CASE WHEN oferta >= 50 THEN 'Outlet del taller' ELSE 'Oferta del taller' END,
                oferta, now() - interval '1 day', now() + interval '120 days', true, 'producto');
        END IF;
    END LOOP;
END
$seed$;

DELETE FROM xqm_catalogo.imagen_producto
WHERE url NOT LIKE 'http://%' AND url NOT LIKE 'https://%';

INSERT INTO xqm_catalogo.imagen_producto (producto_id, url, texto_alt, orden, es_principal)
SELECT p.producto_id,
    CASE
        WHEN c.slug IN ('vasijas', 'platos-y-bowls', 'jarras', 'ceramica')
            THEN 'https://images.unsplash.com/photo-1610701596007-11502861dcfa?auto=format&fit=crop&w=900&q=70'
        WHEN c.slug IN ('caminos-de-mesa', 'manteleria', 'textiles')
            THEN 'https://images.unsplash.com/photo-1528459801416-a9e53bbf4e17?auto=format&fit=crop&w=900&q=70'
        WHEN c.slug IN ('aretes', 'collares', 'pulseras', 'joyeria-artesanal')
            THEN 'https://images.unsplash.com/photo-1535632066927-ab7c9ab60908?auto=format&fit=crop&w=900&q=70'
        WHEN c.slug IN ('patrones-de-crochet', 'patrones-de-tejido', 'patrones-digitales')
            THEN 'https://images.unsplash.com/photo-1512436991641-6745cdb1723f?auto=format&fit=crop&w=900&q=70'
        ELSE 'https://images.unsplash.com/photo-1612208695882-02f2322b7fee?auto=format&fit=crop&w=900&q=70'
    END,
    p.nombre, 0, true
FROM xqm_catalogo.producto p
JOIN xqm_catalogo.categoria c ON c.categoria_id = p.categoria_id
WHERE p.estado = 2
  AND NOT EXISTS (
      SELECT 1 FROM xqm_catalogo.imagen_producto i WHERE i.producto_id = p.producto_id);

UPDATE xqm_catalogo.coleccion SET
    descripcion = 'Joyas, gorros y piezas chicas para obsequiar, de varios talleres.',
    meta_descripcion = 'Regalos artesanales de los talleres de la tienda.'
WHERE slug = 'regalos-especiales';

UPDATE xqm_catalogo.coleccion SET
    descripcion = 'Cerámica y textiles para la mesa, la sala y el comedor.',
    meta_descripcion = 'Piezas para decorar la casa, hechas a mano.'
WHERE slug = 'decora-tu-hogar';

UPDATE xqm_catalogo.coleccion SET
    descripcion = 'Trabajos de edición corta, elegidos entre los talleres.',
    meta_descripcion = 'Selección de piezas artesanales de mayor valor.'
WHERE slug = 'piezas-exclusivas';

UPDATE xqm_catalogo.coleccion SET
    descripcion = 'Prendas tejidas a crochet y los patrones para hacerlas en casa.',
    meta_descripcion = 'Crochet: prendas, accesorios y patrones en PDF.'
WHERE slug = 'mundo-crochet';

INSERT INTO xqm_catalogo.coleccion_producto (coleccion_id, producto_id, orden)
SELECT c.coleccion_id, p.producto_id,
       row_number() OVER (PARTITION BY c.coleccion_id ORDER BY p.producto_id)::int
FROM xqm_catalogo.producto p
JOIN xqm_catalogo.categoria cat ON cat.categoria_id = p.categoria_id
JOIN xqm_catalogo.coleccion c ON
    (c.slug = 'regalos-especiales' AND cat.slug IN ('aretes', 'collares', 'pulseras', 'gorros'))
    OR (c.slug = 'decora-tu-hogar' AND cat.slug IN ('vasijas', 'platos-y-bowls', 'jarras', 'caminos-de-mesa', 'manteleria'))
    OR (c.slug = 'mundo-crochet' AND cat.slug IN ('chompas', 'chalinas', 'mantas', 'bolsos', 'amigurumi', 'patrones-de-crochet'))
WHERE p.estado = 2
  AND NOT EXISTS (
      SELECT 1 FROM xqm_catalogo.coleccion_producto cp
      WHERE cp.coleccion_id = c.coleccion_id AND cp.producto_id = p.producto_id);

INSERT INTO xqm_catalogo.coleccion_producto (coleccion_id, producto_id, orden)
SELECT c.coleccion_id, p.producto_id,
       100 + row_number() OVER (ORDER BY max(v.precio) DESC)::int
FROM xqm_catalogo.producto p
JOIN xqm_catalogo.variante_producto v ON v.producto_id = p.producto_id AND v.activa
JOIN xqm_catalogo.coleccion c ON c.slug = 'piezas-exclusivas'
WHERE p.estado = 2
  AND p.tipo = 1
  AND v.precio >= 260
  AND NOT EXISTS (
      SELECT 1 FROM xqm_catalogo.coleccion_producto cp
      WHERE cp.coleccion_id = c.coleccion_id AND cp.producto_id = p.producto_id)
GROUP BY c.coleccion_id, p.producto_id;

COMMIT;

SELECT c.slug, count(cp.producto_id) AS piezas
FROM xqm_catalogo.coleccion c
LEFT JOIN xqm_catalogo.coleccion_producto cp ON cp.coleccion_id = c.coleccion_id
GROUP BY c.slug
ORDER BY c.slug;
