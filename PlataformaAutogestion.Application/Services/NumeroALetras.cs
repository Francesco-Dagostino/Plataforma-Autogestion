namespace PlataformaAutogestion.Application.Services
{
    // Importe en letras para el recibo (art. 140 LCT pide el neto en números y en letras).
    // Español rioplatense: "un peso", "veintiún mil pesos", "un millón de pesos con 50/100".
    public static class NumeroALetras
    {
        private static readonly string[] Unidades =
        {
            "cero", "uno", "dos", "tres", "cuatro", "cinco", "seis", "siete", "ocho", "nueve", "diez",
            "once", "doce", "trece", "catorce", "quince", "dieciséis", "diecisiete", "dieciocho", "diecinueve",
            "veinte", "veintiuno", "veintidós", "veintitrés", "veinticuatro", "veinticinco", "veintiséis",
            "veintisiete", "veintiocho", "veintinueve"
        };

        private static readonly string[] Decenas =
            { "", "", "", "treinta", "cuarenta", "cincuenta", "sesenta", "setenta", "ochenta", "noventa" };

        private static readonly string[] Centenas =
            { "", "ciento", "doscientos", "trescientos", "cuatrocientos", "quinientos", "seiscientos", "setecientos", "ochocientos", "novecientos" };

        // Máximo soportado: 999.999.999.999,99 (sobra para un sueldo).
        public const decimal ImporteMaximo = 999_999_999_999.99m;

        // Ej.: 2345678.90 -> "dos millones trescientos cuarenta y cinco mil seiscientos setenta y ocho pesos con 90/100".
        public static string ImporteEnLetras(decimal importe)
        {
            if (importe < 0)
                throw new ArgumentOutOfRangeException(nameof(importe), "El importe no puede ser negativo.");
            importe = Math.Round(importe, 2, MidpointRounding.AwayFromZero);
            if (importe > ImporteMaximo)
                throw new ArgumentOutOfRangeException(nameof(importe), "El importe es demasiado grande.");

            var entero = (long)Math.Truncate(importe);
            var centavos = (int)Math.Round((importe - entero) * 100, MidpointRounding.AwayFromZero);

            // "un millón de pesos": con millones exactos va "de" antes de la moneda.
            var de = entero >= 1_000_000 && entero % 1_000_000 == 0 ? " de" : "";
            var moneda = entero == 1 ? "peso" : "pesos";
            return $"{EnteroEnLetras(entero)}{de} {moneda} con {centavos:00}/100";
        }

        // Entero sin moneda, apocopado ("un", "veintiún") porque acompaña a un sustantivo masculino.
        public static string EnteroEnLetras(long n)
        {
            if (n == 0) return "cero";

            var partes = new List<string>();
            var millones = n / 1_000_000;
            var miles = n % 1_000_000 / 1000;
            var resto = n % 1000;

            if (millones > 0)
                partes.Add(millones == 1 ? "un millón" : $"{Apocopar(Menor(millones))} millones");
            if (miles > 0)
                partes.Add(miles == 1 ? "mil" : $"{Apocopar(Menor(miles))} mil");
            if (resto > 0)
                partes.Add(Apocopar(Menor(resto)));

            return string.Join(" ", partes);
        }

        // Texto de un número hasta 999.999 (se usa también para los millones, que pueden llegar a 999.999).
        private static string Menor(long n)
        {
            if (n >= 1000)
            {
                var m = n / 1000;
                var r = n % 1000;
                var mil = m == 1 ? "mil" : $"{Apocopar(Menor(m))} mil";
                return r == 0 ? mil : $"{mil} {Menor(r)}";
            }
            return Centena((int)n);
        }

        private static string Centena(int n)
        {
            if (n == 100) return "cien";
            var c = n / 100;
            var resto = n % 100;
            var sb = new List<string>();
            if (c > 0) sb.Add(Centenas[c]);
            if (resto > 0) sb.Add(Decena(resto));
            return string.Join(" ", sb);
        }

        private static string Decena(int n)
        {
            if (n < 30) return Unidades[n];
            var d = n / 10;
            var u = n % 10;
            return u == 0 ? Decenas[d] : $"{Decenas[d]} y {Unidades[u]}";
        }

        // uno -> un, veintiuno -> veintiún (solo si el número termina en uno; "once" no se toca).
        private static string Apocopar(string texto)
        {
            if (texto.EndsWith("veintiuno")) return texto[..^3] + "ún";
            if (texto == "uno" || texto.EndsWith(" uno")) return texto[..^1];
            return texto;
        }
    }
}
