namespace PrediccionFallas;

public record Parametros(
    double Carga = 1.0,          // factor de carga (0.2 - 1.5)
    double DanoInicial = 0,      // D0: 0 = nueva, 1 = destruida
    double HorasSimular = 6000,
    double Paso = 10,
    double Masa = 500,           // kg
    double K0 = 2.0e6,           // N/m
    double C0 = 2000,            // N·s/m
    double Omega = 40,           // rad/s (frecuencia de excitación)
    double F0 = 60,              // N (fuerza de desbalance nominal)
    double Kd = 0.0004,          // constante de desgaste 1/h
    double UmbralDano = 0.8,
    double VibAlerta = 4.5,      // mm/s RMS (zona B/C ISO 10816)
    double VibCritica = 7.1,     // mm/s RMS (zona C/D)
    double TempAmb = 25,
    double DeltaT = 40,
    double TempMax = 95);

public record Punto(double Horas, double Dano, double VibRms, double Temp);
public record PuntoT(double T, double X);
public record Alerta(string Nivel, string Mensaje);
public record Resultado(
    List<Punto> Serie, double? HorasAlerta, double? HorasFalla, string Causa,
    double FrecNatural, double Zeta, List<Alerta> Alertas, List<PuntoT> Transitoria);

public record Lectura(double Horas, double Carga);

public static class Simulador
{
    // 1) Variables separables:  dD/dt = λ(1-D),  λ = Kd·Carga^1.5   ->  D(t) = 1-(1-D0)e^{-λt}
    static double Dano(Parametros p, double t) =>
        1 - (1 - p.DanoInicial) * Math.Exp(-p.Kd * Math.Pow(p.Carga, 1.5) * t);

    // 2) Segundo orden:  m x'' + c x' + k x = F sin(ωt)   -> |H(jω)| = 1/√((k-mω²)²+(cω)²)
    //    El daño reduce rigidez, aumenta amortiguamiento y desbalance.
    static double Vib(Parametros p, double d)
    {
        var k = p.K0 * (1 - 0.35 * d);
        var c = p.C0 * (1 + 1.5 * d);
        var f = p.F0 * p.Carga * (1 + 4 * d);
        var re = k - p.Masa * p.Omega * p.Omega;
        var im = c * p.Omega;
        var x = f / Math.Sqrt(re * re + im * im);
        return 1000 * p.Omega * x / Math.Sqrt(2); // mm/s RMS
    }

    // 3) Lineal 1er orden (régimen estable de dT/dt = (Tss-T)/τ)
    static double Temp(Parametros p, double d) =>
        p.TempAmb + p.DeltaT * p.Carga * (1 + 0.5 * d);

    public static double AcumularDano(IEnumerable<Lectura> lecturas, double kd = 0.0004)
    {
        double d = 0;
        foreach (var l in lecturas)
            d = 1 - (1 - d) * Math.Exp(-kd * Math.Pow(l.Carga, 1.5) * l.Horas);
        return d;
    }

    public static Resultado Simular(Parametros p)
    {
        var serie = new List<Punto>();
        double? hAlerta = null, hFalla = null;
        string causa = "Sin falla en el horizonte simulado";

        for (double t = 0; t <= p.HorasSimular; t += p.Paso)
        {
            var d = Dano(p, t); var v = Vib(p, d); var T = Temp(p, d);
            serie.Add(new Punto(t, Math.Round(d, 4), Math.Round(v, 3), Math.Round(T, 1)));

            if (hAlerta is null && (v >= p.VibAlerta || d >= 0.75 * p.UmbralDano || T >= p.TempMax - 10))
                hAlerta = t;
            if (hFalla is null)
            {
                if (v >= p.VibCritica) { hFalla = t; causa = "Vibración excede el límite crítico"; }
                else if (d >= p.UmbralDano) { hFalla = t; causa = "Degradación de componentes sobre el umbral"; }
                else if (T >= p.TempMax) { hFalla = t; causa = "Temperatura sobre el máximo"; }
            }
        }

        // Respuesta transitoria al escalón (Laplace): X(s) = (F/s)/(ms²+cs+k)
        var d0 = p.DanoInicial;
        var m = p.Masa; var k = p.K0 * (1 - 0.35 * d0); var c = p.C0 * (1 + 1.5 * d0);
        var wn = Math.Sqrt(k / m); var zeta = c / (2 * Math.Sqrt(k * m));
        var wd = wn * Math.Sqrt(Math.Max(1e-9, 1 - zeta * zeta));
        var f = p.F0 * p.Carga * (1 + 4 * d0);
        var trans = new List<PuntoT>();
        for (int i = 0; i <= 200; i++)
        {
            var t = i * 0.0025;
            var x = f / k * (1 - Math.Exp(-zeta * wn * t) *
                    (Math.Cos(wd * t) + zeta * wn / wd * Math.Sin(wd * t)));
            trans.Add(new PuntoT(Math.Round(t, 4), Math.Round(x * 1000, 5))); // mm
        }

        var alertas = new List<Alerta>();
        if (hFalla is not null)
            alertas.Add(new("critica", $"Falla prevista en ~{hFalla:F0} h: {causa}."));
        if (hAlerta is not null)
            alertas.Add(new(hAlerta <= 0 ? "critica" : "advertencia",
                hAlerta <= 0 ? "La máquina ya está en zona de alerta. Programe mantenimiento ahora."
                             : $"Programe mantenimiento preventivo antes de ~{hAlerta:F0} h."));
        if (alertas.Count == 0)
            alertas.Add(new("ok", "Operación normal en el horizonte simulado."));
        if (p.Carga > 1.2)
            alertas.Add(new("advertencia", "Carga superior al 120 %: el desgaste se acelera."));

        return new Resultado(serie, hAlerta, hFalla, causa, wn, zeta, alertas, trans);
    }
}
