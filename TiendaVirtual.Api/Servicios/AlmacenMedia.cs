using SkiaSharp;
using TiendaVirtual.Intercambio;
using TiendaVirtual.Intercambio.Dto.Sistema;

namespace TiendaVirtual.Api.Servicios
{
    public interface IAlmacenMedia
    {
        Task<ResultadoOperacion<ArchivoGuardadoDto>> GuardarImagenAsync(
            Stream contenido, string proposito, CancellationToken ct);

        Task<ResultadoOperacion<ArchivoGuardadoDto>> GuardarPdfAsync(
            Stream contenido, CancellationToken ct);

        string? RutaFisicaPrivada(string carpeta, string archivo);
    }

    /// <summary>
    /// Misma idea que Lovi: el API recibe el archivo, escribe WebP chico/mediano/grande
    /// y guarda en base de datos solo la ruta. Los documentos de identidad y comprobantes
    /// quedan fuera de la carpeta pública.
    /// </summary>
    public class AlmacenMedia : IAlmacenMedia
    {
        public const long MaxImagenBytes = 5 * 1024 * 1024;
        public const long MaxPdfBytes = 10 * 1024 * 1024;

        private static readonly (string Sufijo, int Ancho)[] Tamanos =
        [
            ("sm", 400),
            ("md", 800),
            ("lg", 1600),
        ];

        private readonly string _raizPublica;
        private readonly string _raizPrivada;

        public AlmacenMedia(IWebHostEnvironment env)
        {
            var wwwroot = env.WebRootPath
                ?? Path.Combine(env.ContentRootPath, "wwwroot");
            _raizPublica = Path.Combine(wwwroot, "media");
            _raizPrivada = Path.Combine(env.ContentRootPath, "App_Data", "privado");
            Directory.CreateDirectory(_raizPublica);
            Directory.CreateDirectory(_raizPrivada);
        }

        public async Task<ResultadoOperacion<ArchivoGuardadoDto>> GuardarImagenAsync(
            Stream contenido, string proposito, CancellationToken ct)
        {
            var carpeta = CarpetaPublica(proposito);
            var privada = CarpetaPrivada(proposito);
            if (carpeta == null && privada == null)
                return ResultadoOperacion<ArchivoGuardadoDto>.SetError("Tipo de archivo no permitido.");

            byte[] bytes;
            try
            {
                bytes = await LeerConTopeAsync(contenido, MaxImagenBytes, ct);
            }
            catch (InvalidOperationException)
            {
                return ResultadoOperacion<ArchivoGuardadoDto>.SetError("La imagen no puede pesar más de 5 MB.");
            }

            if (bytes.Length < 16 || !EsImagen(bytes))
                return ResultadoOperacion<ArchivoGuardadoDto>.SetError(MensajeFormatoNoPermitido(bytes));

            SKBitmap imagen;
            try
            {
                imagen = SKBitmap.Decode(bytes);
            }
            catch (Exception)
            {
                return ResultadoOperacion<ArchivoGuardadoDto>.SetError("No se pudo leer la imagen.");
            }

            if (imagen == null)
                return ResultadoOperacion<ArchivoGuardadoDto>.SetError("No se pudo leer la imagen.");

            using (imagen)
            {
                if (imagen.Width < 1 || imagen.Height < 1 || imagen.Width > 8000 || imagen.Height > 8000)
                    return ResultadoOperacion<ArchivoGuardadoDto>.SetError("La imagen tiene un tamaño no permitido.");

                var id = Guid.NewGuid().ToString("N");
                if (privada != null)
                {
                    var ruta = await GuardarJpegPrivadoAsync(imagen, privada, id, ct);
                    return ResultadoOperacion<ArchivoGuardadoDto>.SetExito(new ArchivoGuardadoDto
                    {
                        Ruta = ruta,
                        Ancho = imagen.Width,
                        Alto = imagen.Height,
                    });
                }

                var publica = await GuardarWebpPublicoAsync(imagen, carpeta!, id, ct);
                return ResultadoOperacion<ArchivoGuardadoDto>.SetExito(new ArchivoGuardadoDto
                {
                    Ruta = publica,
                    Ancho = imagen.Width,
                    Alto = imagen.Height,
                });
            }
        }

        public async Task<ResultadoOperacion<ArchivoGuardadoDto>> GuardarPdfAsync(
            Stream contenido, CancellationToken ct)
        {
            byte[] bytes;
            try
            {
                bytes = await LeerConTopeAsync(contenido, MaxPdfBytes, ct);
            }
            catch (InvalidOperationException)
            {
                return ResultadoOperacion<ArchivoGuardadoDto>.SetError("El PDF no puede pesar más de 10 MB.");
            }

            if (bytes.Length < 5 || !EsPdf(bytes))
                return ResultadoOperacion<ArchivoGuardadoDto>.SetError("El archivo debe ser un PDF.");

            var id = Guid.NewGuid().ToString("N");
            var relativo = Path.Combine("patrones", $"{id}.pdf");
            var fisico = Path.Combine(_raizPublica, relativo);
            Directory.CreateDirectory(Path.GetDirectoryName(fisico)!);
            await File.WriteAllBytesAsync(fisico, bytes, ct);

            return ResultadoOperacion<ArchivoGuardadoDto>.SetExito(new ArchivoGuardadoDto
            {
                Ruta = "patrones/" + id + ".pdf",
            });
        }

        public string? RutaFisicaPrivada(string carpeta, string archivo)
        {
            if (carpeta is not ("kyc" or "envios" or "resenas"))
                return null;
            if (archivo.Length != 36 || !archivo.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                return null;
            if (!archivo.Take(32).All(Uri.IsHexDigit))
                return null;

            var raiz = Path.GetFullPath(_raizPrivada);
            var fisico = Path.GetFullPath(Path.Combine(raiz, carpeta, archivo));
            if (!fisico.StartsWith(raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return null;
            return File.Exists(fisico) ? fisico : null;
        }

        private Task<string> GuardarWebpPublicoAsync(SKBitmap original, string carpeta, string id, CancellationToken ct)
        {
            var directorio = Path.Combine(_raizPublica, carpeta.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(directorio);

            foreach (var (sufijo, anchoMax) in Tamanos)
            {
                ct.ThrowIfCancellationRequested();
                var destino = Path.Combine(directorio, $"{id}-{sufijo}.webp");
                Guardar(original, destino, anchoMax, SKEncodedImageFormat.Webp, 80);
            }

            return Task.FromResult($"{carpeta}/{id}");
        }

        private Task<string> GuardarJpegPrivadoAsync(SKBitmap original, string carpeta, string id, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var directorio = Path.Combine(_raizPrivada, carpeta);
            Directory.CreateDirectory(directorio);
            var destino = Path.Combine(directorio, $"{id}.jpg");
            Guardar(original, destino, 2000, SKEncodedImageFormat.Jpeg, 82);
            return Task.FromResult($"privado/{carpeta}/{id}.jpg");
        }

        private static void Guardar(SKBitmap original, string destino, int anchoMax, SKEncodedImageFormat formato, int calidad)
        {
            using var escalada = Escalar(original, anchoMax);
            using var imagen = SKImage.FromBitmap(escalada);
            using var data = imagen.Encode(formato, calidad);
            using var fs = File.Open(destino, FileMode.Create, FileAccess.Write, FileShare.Read);
            data.SaveTo(fs);
        }

        private static SKBitmap Escalar(SKBitmap origen, int anchoMax)
        {
            if (origen.Width <= anchoMax)
                return origen.Copy();

            var alto = Math.Max(1, (int)Math.Round(origen.Height * (anchoMax / (double)origen.Width)));
            var info = new SKImageInfo(anchoMax, alto, origen.ColorType, origen.AlphaType);
            return origen.Resize(info, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
                ?? origen.Copy();
        }

        private static string? CarpetaPublica(string? proposito) => (proposito ?? "").Trim().ToLowerInvariant() switch
        {
            "producto" or "imagen" => "productos",
            "logo" => "tiendas/logos",
            "carrusel" => "inicio/carrusel",
            "franja" => "inicio/franjas",
            "aviso" => "inicio/avisos",
            "resena" => "resenas",
            _ => null,
        };

        private static string? CarpetaPrivada(string? proposito) => (proposito ?? "").Trim().ToLowerInvariant() switch
        {
            "kyc" => "kyc",
            "envio" => "envios",
            _ => null,
        };

        private static async Task<byte[]> LeerConTopeAsync(Stream contenido, long tope, CancellationToken ct)
        {
            await using var ms = new MemoryStream();
            var buffer = new byte[81920];
            long total = 0;
            int leidos;
            while ((leidos = await contenido.ReadAsync(buffer, ct)) > 0)
            {
                total += leidos;
                if (total > tope)
                    throw new InvalidOperationException("archivo-demasiado-grande");
                ms.Write(buffer, 0, leidos);
            }
            return ms.ToArray();
        }

        /// <summary>El nombre ".jpg" puede mentir: indica el formato real (HEIC del iPhone, AVIF de la web).</summary>
        private static string MensajeFormatoNoPermitido(byte[] b)
        {
            if (b.Length >= 12 && b[4] == (byte)'f' && b[5] == (byte)'t' && b[6] == (byte)'y' && b[7] == (byte)'p')
            {
                var marca = System.Text.Encoding.ASCII.GetString(b, 8, 4);
                if (marca is "avif" or "avis")
                    return "La imagen está en formato AVIF aunque se llame .jpg. Guárdala como JPG, PNG o WebP.";
                if (marca is "heic" or "heix" or "hevc" or "hevx" or "mif1" or "msf1")
                    return "La foto está en formato HEIC (iPhone) aunque se llame .jpg. Guárdala como JPG, PNG o WebP.";
            }
            return "Formato no permitido. Solo JPG, PNG o WebP.";
        }

        private static bool EsImagen(byte[] b) => EsJpeg(b) || EsPng(b) || EsWebp(b);

        private static bool EsJpeg(byte[] b) =>
            b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;

        private static bool EsPng(byte[] b) =>
            b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;

        private static bool EsWebp(byte[] b) =>
            b.Length > 12
            && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46
            && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50;

        private static bool EsPdf(byte[] b) =>
            b.Length > 4 && b[0] == 0x25 && b[1] == 0x50 && b[2] == 0x44 && b[3] == 0x46;
    }
}
