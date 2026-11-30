-- Atributos de filtro (talla, color, material) y vínculo con categoría/producto/variante.
-- Idempotente. No borra opciones_variante del vendedor.

BEGIN;

ALTER TABLE xqm_catalogo.categoria
    ADD COLUMN IF NOT EXISTS texto_alt varchar(250);

CREATE TABLE IF NOT EXISTS xqm_catalogo.atributo (
    atributo_id     serial PRIMARY KEY,
    nombre          varchar(100) NOT NULL,
    slug            varchar(100) NOT NULL,
    tipo            varchar(20) NOT NULL DEFAULT 'texto',
    nivel           varchar(20) NOT NULL DEFAULT 'variante',
    orden           integer NOT NULL DEFAULT 0,
    usar_en_filtro  boolean NOT NULL DEFAULT true,
    activo          boolean NOT NULL DEFAULT true,
    CONSTRAINT uq_atributo_slug UNIQUE (slug),
    CONSTRAINT chk_atributo_tipo CHECK (tipo IN ('texto', 'color', 'numero')),
    CONSTRAINT chk_atributo_nivel CHECK (nivel IN ('variante', 'producto'))
);

CREATE TABLE IF NOT EXISTS xqm_catalogo.atributo_valor (
    atributo_valor_id serial PRIMARY KEY,
    atributo_id       integer NOT NULL REFERENCES xqm_catalogo.atributo (atributo_id) ON DELETE CASCADE,
    valor             varchar(120) NOT NULL,
    slug              varchar(120) NOT NULL,
    codigo_hex        varchar(7),
    activo            boolean NOT NULL DEFAULT true,
    orden             integer NOT NULL DEFAULT 0,
    CONSTRAINT uq_atributo_valor_slug UNIQUE (atributo_id, slug)
);

CREATE INDEX IF NOT EXISTS ix_atributo_valor_atributo
    ON xqm_catalogo.atributo_valor (atributo_id, activo, orden);

CREATE TABLE IF NOT EXISTS xqm_catalogo.categoria_atributo (
    categoria_id integer NOT NULL REFERENCES xqm_catalogo.categoria (categoria_id) ON DELETE CASCADE,
    atributo_id  integer NOT NULL REFERENCES xqm_catalogo.atributo (atributo_id) ON DELETE CASCADE,
    PRIMARY KEY (categoria_id, atributo_id)
);

CREATE TABLE IF NOT EXISTS xqm_catalogo.producto_atributo_valor (
    producto_id       integer NOT NULL REFERENCES xqm_catalogo.producto (producto_id) ON DELETE CASCADE,
    atributo_valor_id integer NOT NULL REFERENCES xqm_catalogo.atributo_valor (atributo_valor_id) ON DELETE CASCADE,
    PRIMARY KEY (producto_id, atributo_valor_id)
);

CREATE TABLE IF NOT EXISTS xqm_catalogo.variante_atributo_valor (
    variante_id       integer NOT NULL REFERENCES xqm_catalogo.variante_producto (variante_id) ON DELETE CASCADE,
    atributo_valor_id integer NOT NULL REFERENCES xqm_catalogo.atributo_valor (atributo_valor_id) ON DELETE CASCADE,
    PRIMARY KEY (variante_id, atributo_valor_id)
);

INSERT INTO xqm_catalogo.atributo (nombre, slug, tipo, nivel, orden, usar_en_filtro, activo)
SELECT v.nombre, v.slug, v.tipo, v.nivel, v.orden, true, true
FROM (VALUES
    ('Material', 'material', 'texto', 'producto', 1),
    ('Color', 'color', 'color', 'variante', 2),
    ('Talla', 'talla', 'texto', 'variante', 3)
) AS v(nombre, slug, tipo, nivel, orden)
WHERE NOT EXISTS (SELECT 1 FROM xqm_catalogo.atributo a WHERE a.slug = v.slug);

INSERT INTO xqm_catalogo.atributo_valor (atributo_id, valor, slug, codigo_hex, orden)
SELECT a.atributo_id, v.valor, v.slug, v.hex, v.orden
FROM xqm_catalogo.atributo a
JOIN (VALUES
    ('material', 'Alpaca', 'alpaca', NULL, 1),
    ('material', 'Algodón', 'algodon', NULL, 2),
    ('material', 'Cerámica', 'ceramica', NULL, 3),
    ('material', 'Plata', 'plata', NULL, 4),
    ('material', 'Lana', 'lana', NULL, 5),
    ('color', 'Natural', 'natural', '#c4b59a', 1),
    ('color', 'Terracota', 'terracota', '#c45c26', 2),
    ('color', 'Negro', 'negro', '#222222', 3),
    ('color', 'Blanco', 'blanco', '#f5f5f0', 4),
    ('color', 'Azul', 'azul', '#2c4a7c', 5),
    ('talla', 'Único', 'unico', NULL, 1),
    ('talla', 'S', 's', NULL, 2),
    ('talla', 'M', 'm', NULL, 3),
    ('talla', 'L', 'l', NULL, 4)
) AS v(attr, valor, slug, hex, orden) ON a.slug = v.attr
WHERE NOT EXISTS (
    SELECT 1 FROM xqm_catalogo.atributo_valor av
    WHERE av.atributo_id = a.atributo_id AND av.slug = v.slug
);

INSERT INTO xqm_catalogo.categoria_atributo (categoria_id, atributo_id)
SELECT c.categoria_id, a.atributo_id
FROM xqm_catalogo.categoria c
CROSS JOIN xqm_catalogo.atributo a
WHERE a.slug = 'material'
  AND c.slug IN ('ceramica', 'tejidos-a-crochet', 'textiles', 'joyeria-artesanal')
  AND NOT EXISTS (
      SELECT 1 FROM xqm_catalogo.categoria_atributo ca
      WHERE ca.categoria_id = c.categoria_id AND ca.atributo_id = a.atributo_id
  );

INSERT INTO xqm_catalogo.categoria_atributo (categoria_id, atributo_id)
SELECT c.categoria_id, a.atributo_id
FROM xqm_catalogo.categoria c
CROSS JOIN xqm_catalogo.atributo a
WHERE a.slug = 'color'
  AND c.slug IN ('tejidos-a-crochet', 'textiles', 'ceramica')
  AND NOT EXISTS (
      SELECT 1 FROM xqm_catalogo.categoria_atributo ca
      WHERE ca.categoria_id = c.categoria_id AND ca.atributo_id = a.atributo_id
  );

INSERT INTO xqm_catalogo.categoria_atributo (categoria_id, atributo_id)
SELECT c.categoria_id, a.atributo_id
FROM xqm_catalogo.categoria c
CROSS JOIN xqm_catalogo.atributo a
WHERE a.slug = 'talla'
  AND c.slug IN ('tejidos-a-crochet')
  AND NOT EXISTS (
      SELECT 1 FROM xqm_catalogo.categoria_atributo ca
      WHERE ca.categoria_id = c.categoria_id AND ca.atributo_id = a.atributo_id
  );

COMMIT;

SELECT 'atributos_filtro listo' AS resultado;
