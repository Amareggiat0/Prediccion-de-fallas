# Predicción de fallas en maquinaria industrial

API ASP.NET Core (.NET 10) + interfaz web. Simula desgaste, vibración y temperatura, y predice cuándo hacer mantenimiento.

## Modelo matemático
| Fenómeno | Ecuación | Método |
|---|---|---|
| Desgaste | dD/dt = λ(1−D), λ = Kd·C^1.5 | Variables separables → D(t)=1−(1−D0)e^(−λt) |
| Temperatura | τ dT/dt + T = Tamb + ΔT·C·(1+0.5D) | EDO lineal 1er orden |
| Vibración | m x'' + c x' + k x = F sin(ωt) | 2º orden; amplitud con \|H(jω)\| |
| Respuesta transitoria | X(s) = F/[s(ms²+cs+k)] | Transformada de Laplace inversa |

El daño D degrada k, aumenta c y el desbalance F, acoplando las tres ecuaciones.

## Ejecutar local
    dotnet run   # http://localhost:8080

## Endpoints
POST /api/simular · POST/GET/DELETE /api/lecturas · GET /api/estado
