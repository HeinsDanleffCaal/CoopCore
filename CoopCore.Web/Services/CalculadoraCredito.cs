namespace CoopCore.Web.Services;

public record CuotaPlan(int Numero, DateTime FechaVencimiento, decimal Capital,
                        decimal Interes, decimal Cuota, decimal Saldo);

public static class CalculadoraCredito
{
    // Cuota nivelada (sistema francés): C = P * i / (1 - (1 + i)^-n)
    public static decimal CalcularCuota(decimal monto, decimal tasaAnual, int plazoMeses)
    {
        if (monto <= 0) throw new ArgumentException("El monto debe ser mayor que cero.");
        if (plazoMeses <= 0) throw new ArgumentException("El plazo debe ser mayor que cero.");

        if (tasaAnual == 0) return Math.Round(monto / plazoMeses, 2);

        double i = (double)tasaAnual / 100 / 12;
        double cuota = (double)monto * i / (1 - Math.Pow(1 + i, -plazoMeses));
        return Math.Round((decimal)cuota, 2, MidpointRounding.AwayFromZero);
    }

    // Plan de pagos completo, cuota por cuota
    public static List<CuotaPlan> GenerarPlan(decimal monto, decimal tasaAnual, int plazoMeses, DateTime fechaDesembolso)
    {
        var cuota = CalcularCuota(monto, tasaAnual, plazoMeses);
        decimal tasaMensual = tasaAnual / 100m / 12m;
        decimal saldo = monto;
        var plan = new List<CuotaPlan>();

        for (int n = 1; n <= plazoMeses; n++)
        {
            decimal interes = Math.Round(saldo * tasaMensual, 2, MidpointRounding.AwayFromZero);
            // En la última cuota se paga todo el saldo restante (ajusta los centavos de redondeo)
            decimal capital = n == plazoMeses ? saldo : cuota - interes;
            saldo -= capital;

            plan.Add(new CuotaPlan(n, fechaDesembolso.AddMonths(n), capital, interes, capital + interes, saldo));
        }

        return plan;
    }
}