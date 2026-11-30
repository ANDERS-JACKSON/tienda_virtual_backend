-- Cambio del panel de administración y del catálogo público.
-- Base: PostgreSQL (esquemas xqm_*). No borra datos.
--
-- El panel de administración NO necesita tablas nuevas.
-- El ingreso se separa en la aplicación:
--   canal "tienda"  -> rechaza roles ADMIN y VERIFICADOR
--   canal "admin"   -> solo acepta ADMIN y VERIFICADOR
--
-- Los apellidos se guardan juntos en persona.apellido_paterno.
-- apellido_materno ya es nullable; las cuentas viejas conservan ese dato
-- y la pantalla lo muestra unido hasta que la persona actualice su perfil.
--
-- Outlet (menú) filtra ofertas vigentes con porcentaje_descuento >= 50.
-- No hace falta una columna nueva: oferta.porcentaje_descuento ya existe.

-- Los archivos ya no usan Cloudinary. La ruta sigue siendo un texto
-- (imagen.url, archivo_patron_url, etc.). El API escribe los archivos:
--   wwwroot/media/{carpeta}/{id}-sm|md|lg.webp   imágenes públicas
--   wwwroot/media/patrones/{id}.pdf              PDF de patrón
--   App_Data/privado/...                         DNI, comprobantes y reclamos
-- No hay tabla nueva.

SELECT 'Sin cambios de esquema. El panel se separa por canal de login y por el build del frontend. Los archivos se guardan en disco, no en Cloudinary.' AS resultado;
