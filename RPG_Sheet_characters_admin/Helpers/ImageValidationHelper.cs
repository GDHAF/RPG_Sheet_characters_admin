namespace RPG_Sheet_characters_admin.Helpers
{
    /// <summary>
    /// Validação de assinatura (magic bytes), tamanho e renderização segura de imagens enviadas.
    /// </summary>
    internal static class ImageValidationHelper
    {
        public const int MaxImageBytes = 5 * 1024 * 1024; // 5 MB

        public static bool TryValidate(byte[]? data, out string errorMessage)
        {
            if (data == null || data.Length == 0)
            {
                errorMessage = "O arquivo de imagem está vazio.";
                return false;
            }

            if (data.Length > MaxImageBytes)
            {
                errorMessage = "A imagem excede o limite máximo permitido de 5 MB.";
                return false;
            }

            if (DetectMimeType(data) is null)
            {
                errorMessage = "Formato de imagem inválido. Envie apenas JPEG, PNG, GIF ou WebP.";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        public static string SanitizeFileName(string? fileName, string fallback = "imagem.png")
        {
            var clean = Path.GetFileName(fileName ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(clean))
            {
                return fallback;
            }

            return clean.Length > 255 ? clean[..255] : clean;
        }

        public static string ToDataUrl(byte[]? data, string fallbackUrl = "/img/Gamma_Future_Simbolo.png")
        {
            if (data == null || data.Length == 0)
            {
                return fallbackUrl;
            }

            var mime = DetectMimeType(data);
            if (mime is null)
            {
                return fallbackUrl;
            }

            return $"data:{mime};base64,{Convert.ToBase64String(data)}";
        }

        public static string? DetectMimeType(byte[] data)
        {
            if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF)
            {
                return "image/jpeg";
            }

            if (data.Length >= 8 &&
                data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 &&
                data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
            {
                return "image/png";
            }

            if (data.Length >= 6 &&
                data[0] == 0x47 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x38 &&
                (data[4] == 0x37 || data[4] == 0x39) && data[5] == 0x61)
            {
                return "image/gif";
            }

            if (data.Length >= 12 &&
                data[0] == 0x52 && data[1] == 0x49 && data[2] == 0x46 && data[3] == 0x46 &&
                data[8] == 0x57 && data[9] == 0x45 && data[10] == 0x42 && data[11] == 0x50)
            {
                return "image/webp";
            }

            return null;
        }
    }
}
