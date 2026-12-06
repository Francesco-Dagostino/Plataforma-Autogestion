namespace PlataformaAutogestion.Domain.Security
{
    // Valida un CUIL de persona (11 dígitos) con su dígito verificador (módulo 11).
    public static class CuilValidator
    {
        private static readonly int[] Weights = { 5, 4, 3, 2, 7, 6, 5, 4, 3, 2 };
        private static readonly int[] PersonPrefixes = { 20, 23, 24, 27 };

        public static bool IsValid(long cuil)
        {
            if (cuil < 10000000000L || cuil > 99999999999L) return false;

            var digits = cuil.ToString();
            var prefix = int.Parse(digits[..2]);
            if (!PersonPrefixes.Contains(prefix)) return false;

            var check = digits[10] - '0';
            var rest = Remainder(digits[..10]);

            // Caso normal: dígito = 11 - resto (0 si el resto es 0). Con resto 1 no existe dígito válido.
            if (rest != 1 && check == (rest == 0 ? 0 : 11 - rest)) return true;

            // Reasignación de AFIP cuando el resto da 1: el prefijo pasa a 23 y el dígito a 9 (prefijo original 20)
            // o 4 (prefijo original 27). Se valida recalculando el resto con el prefijo original.
            if (prefix != 23) return false;
            var original = check switch { 9 => "20", 4 => "27", _ => null };
            return original != null && Remainder(original + digits[2..10]) == 1;
        }

        private static int Remainder(string body)
        {
            var sum = 0;
            for (var i = 0; i < 10; i++) sum += (body[i] - '0') * Weights[i];
            return sum % 11;
        }
    }
}
