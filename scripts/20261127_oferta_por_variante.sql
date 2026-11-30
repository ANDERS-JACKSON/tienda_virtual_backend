-- Ofertas que pueden cubrir todo el producto o solo algunas variantes.
-- Base: PostgreSQL, esquema xqm_catalogo.
-- Las ofertas existentes quedan con alcance 'producto' y siguen aplicando a todas las variantes.

ALTER TABLE xqm_catalogo.oferta
    ADD COLUMN IF NOT EXISTS alcance varchar(15) NOT NULL DEFAULT 'producto';

CREATE TABLE IF NOT EXISTS xqm_catalogo.oferta_variante (
    oferta_id integer NOT NULL,
    variante_id integer NOT NULL,
    CONSTRAINT pk_oferta_variante PRIMARY KEY (oferta_id, variante_id),
    CONSTRAINT fk_oferta_variante_oferta
        FOREIGN KEY (oferta_id) REFERENCES xqm_catalogo.oferta (oferta_id) ON DELETE CASCADE,
    CONSTRAINT fk_oferta_variante_variante
        FOREIGN KEY (variante_id) REFERENCES xqm_catalogo.variante_producto (variante_id) ON DELETE CASCADE
);

CREATE INDEX IF NOT EXISTS idx_oferta_variante_variante
    ON xqm_catalogo.oferta_variante (variante_id);

CREATE INDEX IF NOT EXISTS idx_oferta_alcance
    ON xqm_catalogo.oferta (alcance);

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM pg_constraint WHERE conname = 'chk_oferta_alcance'
    ) THEN
        ALTER TABLE xqm_catalogo.oferta
            ADD CONSTRAINT chk_oferta_alcance
            CHECK (alcance IN ('producto', 'variante'));
    END IF;
END $$;

SELECT 'oferta ahora tiene alcance; oferta_variante guarda las variantes alcanzadas.' AS resultado;
