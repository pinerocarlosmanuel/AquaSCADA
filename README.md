# AquaSCADA · Bombeo de agua UCI

Aplicación SCADA de escritorio para **supervisión y control del sistema de bombeo de agua de la Universidad de las Ciencias Informáticas (UCI, La Habana, Cuba)**: fuentes **Rincón 5** (principal) y **Ariguanabo** (alternativa), **tanque apoyado**, **estación de bombeo al campus** con programa horario, reparto por zonas (residencias, docencia, comedores, hospital) y calidad del agua. Los sensores y actuadores se comunican mediante **MQTT** con mensajes **JSON**, y la aplicación corre en un PC local con **C# + Avalonia UI**.

> La investigación que fundamenta el modelo (fuentes, horarios, afectaciones documentadas y separación explícita entre **hechos** y **supuestos de simulación**) está en [`docs/investigacion-uci.md`](docs/investigacion-uci.md).

![Captura de AquaSCADA](docs/captura-aquascada.png)

---

## Características

- **Dashboard en tiempo real** con tema oscuro industrial:
  - **Sinóptico animado de la red UCI**: Rincón 5 y Ariguanabo → tanque apoyado (forma de hongo, 3 000 m³) → estación de bombeo → campus con caudales por zona, presión de red, programa horario y aviso de riesgo para pisos superiores.
  - **4 tarjetas KPI** con sparkline de los últimos 60 s: nivel del tanque apoyado, volumen almacenado, caudal de bombeo al campus y volumen bombeado en el día.
  - **Gráfica de tendencia** de los últimos 3 minutos para cualquier señal analógica del catálogo (selector desplegable).
  - **Calidad del agua** en línea: pH, turbidez, cloro residual, temperatura y conductividad, con rangos normales y alertas.
  - **Registro de eventos** con marcas de tiempo: conexión, telemetría recibida, cambios de estado, comandos enviados, alertas por valores fuera de rango y presión baja (< 2,0 bar) con bombeo en marcha.
- **Control de la red por MQTT**: marcha/paro/automático de Rincón 5, marcha/paro manual de Ariguanabo, marcha/paro/automático de la estación de bombeo y ajuste del nivel objetivo de llenado (40–95 %) con histéresis de 5 %.
- **Operación fiel al esquema real**:
  - Rincón 5 llena el tanque automáticamente con histéresis (arranca a ≤ objetivo − 5 % y para al alcanzar el objetivo).
  - La estación de bombeo sigue el **programa horario** (06:30–08:30, 17:00–21:00 y 22:00–23:00) o el control manual.
  - Protecciones: nivel alto (≥ 97 %) detiene las fuentes; nivel bajo (≤ 8 %) detiene el bombeo por riesgo de marcha en seco y no se arranca por debajo de 15 %.
  - La presión de red depende del nivel del tanque (cae por debajo de 2,0 bar con niveles bajos, explicando la afectación a los pisos 3.º–5.º).
  - El bombeo acumula el volumen diario (7 h × 460 m³/h = 3 220 m³/día, en línea con la norma histórica de 3 200 m³/día) y se reinicia a medianoche.
- **Vigilancia de datos obsoletos**: si una señal deja de recibirse durante más de 6 s, se marca como *Desactualizado* y el sinóptico indica «Esperando telemetría…».
- **Catálogo de señales** con unidades, formato, rangos normales y alarmas; las señales MQTT no catalogadas se registran dinámicamente.
- **Reconexión automática**: la app se conecta al broker al iniciar, se reconecta si se cae la conexión y vuelve a suscribirse.
- **Simulador incluido** (PLC/ESP32 virtual) para probar todo el sistema sin hardware.

---

## Estructura del proyecto

```
AquaSCADA.sln
├── src/
│   ├── AquaScada.Core/        Biblioteca .NET sin dependencias de UI: catálogo, códec JSON,
│   │                          histórico en memoria, cliente MQTT y motor SCADA (ScadaEngine).
│   ├── AquaScada.Simulator/   Simulador de la red UCI (consola): publica telemetría y obedece comandos.
│   └── AquaScada.App/         Aplicación de escritorio Avalonia UI (MVVM, controles dibujados a mano).
├── tests/
│   └── AquaScada.Core.Tests/  Pruebas unitarias e integración con MQTT (xUnit).
└── docs/
    ├── investigacion-uci.md   Fuentes, hechos confirmados y supuestos de simulación.
    └── captura-aquascada.png  Captura de pantalla.
```

---

## Requisitos

- **.NET 8 SDK** (probado con 8.0.428).
- Un **broker MQTT** accesible, por ejemplo [Mosquitto](https://mosquitto.org/) escuchando en `localhost:1883`.
- Linux con escritorio (probado en Ubuntu 24.04 / GNOME) o Windows. No requiere credenciales MQTT por defecto.

> **Nota sobre este equipo:** el SDK está instalado sin privilegios en `~/.dotnet`, por lo que no está en el `PATH` del sistema. Antes de usar `dotnet` (o el ejecutable ya compilado) ejecuta:
>
> ```bash
> export PATH="$HOME/.dotnet:$PATH"
> export DOTNET_ROOT="$HOME/.dotnet"
> ```
>
> `DOTNET_ROOT` es necesario para lanzar directamente el binario `AquaScada` sin pasar por `dotnet run`.

---

## Puesta en marcha rápida

### 1. Broker MQTT

```bash
mosquitto -v            # o el servicio ya instalado: snap start mosquitto
```

### 2. Compilar

```bash
dotnet build AquaScada.sln
```

### 3. Simulador de la red UCI (terminal 1)

```bash
dotnet run --project src/AquaScada.Simulator
```

El simulador publica las **23 señales** retenidas cada segundo y reacciona a los comandos. Estado inicial: hora simulada **16:40**, tanque al **76 %** (2 280 m³), nivel objetivo 85 %, Rincón 5 en llenado automático, Ariguanabo detenida y estación de bombeo detenida hasta la ventana de las **17:00** (a los ~20 s reales con `--speed 60`). El día simulado completo dura 24 min.

Opciones (`dotnet run --project src/AquaScada.Simulator -- --help`):

| Opción | Valor por defecto | Descripción |
|---|---|---|
| `--host <host>` | `localhost` | Broker MQTT |
| `--port <puerto>` | `1883` | Puerto del broker |
| `--interval <ms>` | `1000` | Periodo de publicación (mínimo 100 ms) |
| `--speed <factor>` | `60` | Aceleración del tiempo simulado (`1` = tiempo real, `60` = 1 min simulado por segundo) |
| `-h`, `--help` | — | Ayuda |

Programa de bombeo al campus (hora simulada): **06:30–08:30**, **17:00–21:00** y **22:00–23:00**. Protecciones: las fuentes se detienen a ≥ 97 % y no arrancan por encima de ese nivel; el bombeo no arranca con nivel ≤ 15 %, se detiene a ≤ 8 % y queda bloqueado hasta la próxima ventana; con nivel bajo la presión cae por debajo de 2 bar.

### 4. Aplicación SCADA (terminal 2)

```bash
dotnet run --project src/AquaScada.App
```

La app se conecta automáticamente a `localhost:1883` (la dirección y el puerto se pueden editar en la cabecera). En la primera ejecución, o tras cambios en XAML, `dotnet run` compila y arranca.

---

## Convención MQTT

- **Raíz de la red:** `aquascada/uci`
- **Telemetría:** `aquascada/uci/{dispositivo}/{variable}` → `{"value": 72.4, "unit": "%"}` · QoS 0, **retain = true**
- **Comandos:** `aquascada/uci/{dispositivo}/cmd` → JSON con la acción · QoS 1, retain = false

La aplicación se suscribe a `aquascada/uci/#` e ignora los tópicos `/cmd`. El simulador se suscribe a `aquascada/uci/+/cmd`.

### Señales de telemetría

| Dispositivo | Variable | Unidad | Rango normal | Descripción |
|---|---|---|---|---|
| `rincon5` | `estado` | 0/1 | — | Pozo Rincón 5 (fuente principal) en marcha |
| `rincon5` | `caudal` | m³/h | ≤ 330 | Caudal de Rincón 5 (nominal 300) |
| `rincon5` | `corriente` | A | ≤ 165 | Corriente de la bomba sumergible |
| `ariguanabo` | `estado` | 0/1 | — | Fuente alternativa Ariguanabo en marcha |
| `ariguanabo` | `caudal` | m³/h | ≤ 205 | Caudal de Ariguanabo (nominal 180) |
| `ariguanabo` | `corriente` | A | ≤ 115 | Corriente de la bomba de Ariguanabo |
| `tanque` | `nivel` | % | 20 – 95 | Nivel del tanque apoyado (KPI, gráfica) |
| `tanque` | `volumen` | m³ | — | Volumen almacenado, capacidad 3 000 m³ (KPI, gráfica) |
| `tanque` | `setpoint` | % | 40 – 95 | Nivel objetivo de llenado automático |
| `bombeo` | `estado` | 0/1 | — | Estación de bombeo al campus en marcha |
| `bombeo` | `caudal` | m³/h | ≤ 505 | Caudal de bombeo al campus (nominal 460) (KPI, gráfica) |
| `bombeo` | `presion` | bar | — | Presión de red (alerta si < 2,0 bar con bombeo en marcha) |
| `bombeo` | `corriente` | A | ≤ 155 | Corriente de la estación de bombeo |
| `bombeo` | `volumen_dia` | m³ | — | Bombeo acumulado del día (KPI, gráfica) |
| `residencias` | `caudal` | m³/h | — | Caudal derivado a residencias estudiantiles (45 %) |
| `docencia` | `caudal` | m³/h | — | Caudal derivado al área docente (25 %) |
| `comedores` | `caudal` | m³/h | — | Caudal derivado a comedores y servicios (20 %) |
| `hospital` | `caudal` | m³/h | — | Caudal derivado a hospital y policlínico (10 %) |
| `calidad` | `ph` | — | 6.5 – 8.5 | pH del agua |
| `calidad` | `turbidez` | NTU | ≤ 1.0 | Turbidez |
| `calidad` | `cloro` | mg/L | 0.2 – 1.5 | Cloro residual |
| `calidad` | `temperatura` | °C | 10 – 32 | Temperatura del agua |
| `calidad` | `conductividad` | µS/cm | 200 – 800 | Conductividad |

Cualquier otro tópico `aquascada/uci/{dispositivo}/{variable}` con JSON `{"value": ...}` se añade dinámicamente al selector de tendencias.

### Comandos

| Tópico | Payload | Efecto |
|---|---|---|
| `aquascada/uci/rincon5/cmd` | `{"command":"start"}` / `{"command":"stop"}` / `{"command":"auto"}` | Marcha / paro manual (desactiva el automatismo) / reactiva el llenado automático |
| `aquascada/uci/ariguanabo/cmd` | `{"command":"start"}` / `{"command":"stop"}` | Marcha / paro de la fuente alternativa (respaldo manual; `auto` se rechaza) |
| `aquascada/uci/bombeo/cmd` | `{"command":"start"}` / `{"command":"stop"}` / `{"command":"auto"}` | Marcha / paro manual de la estación de bombeo / reactiva el programa horario |
| `aquascada/uci/tanque/cmd` | `{"command":"set_level","value":85}` | Fija el nivel objetivo (40–95 %) y activa el llenado automático de Rincón 5 con histéresis de 5 % |

> Las fuentes y el bombeo respetan las protecciones por nivel alto/bajo aunque el comando sea manual: `start` se rechaza si el nivel está en el límite peligroso y la protección detiene la marcha si se alcanza durante la operación.

### Ejemplos con `mosquitto_pub` / `mosquitto_sub`

```bash
# Escuchar toda la telemetría
mosquitto_sub -h localhost -t 'aquascada/uci/#' -v

# Inyectar una lectura (p. ej. desde un ESP32 o para probar alarmas)
mosquitto_pub -h localhost -t aquascada/uci/calidad/ph -m '{"value": 8.9, "unit": ""}'
mosquitto_pub -h localhost -t aquascada/uci/tanque/nivel -m '{"value": 12.0, "unit": "%"}' -r

# Comandos
mosquitto_pub -h localhost -t aquascada/uci/rincon5/cmd -m '{"command":"stop"}'
mosquitto_pub -h localhost -t aquascada/uci/ariguanabo/cmd -m '{"command":"start"}'
mosquitto_pub -h localhost -t aquascada/uci/bombeo/cmd -m '{"command":"start"}'
mosquitto_pub -h localhost -t aquascada/uci/tanque/cmd -m '{"command":"set_level","value":90}'
```

> Los comandos enviados desde la interfaz aparecen en el registro de eventos con el tópico de destino. Los mensajes JSON mal formados se descartan y se avisa en el registro (con límite de frecuencia por tópico).

---

## Sensores y actuadores reales

Para conectar hardware real (ESP32, PLC con gateway MQTT, Node-RED, etc.) basta con que:

1. Publique lecturas en `aquascada/uci/{dispositivo}/{variable}` con el payload `{"value": <número>, "unit": "<unidad>"}` (retain recomendado para que la app reciba el último valor al conectarse).
2. Se suscriba a `aquascada/uci/{dispositivo}/cmd` y ejecute la acción indicada por `command`.
3. Publique el estado resultante (por ejemplo `estado` de la bomba, `nivel`, `caudal`) tras ejecutar el comando.

El simulador (`src/AquaScada.Simulator/PlantaSimulada.cs`) sirve de referencia completa de este contrato.

---

## Pruebas

```bash
dotnet test AquaScada.sln
```

- **72 pruebas unitarias**: catálogo de 23 señales, códec de telemetría/comandos, evaluación de rangos, histórico circular y lógica de la red simulada (llenado automático con histéresis, ventanas horarias, protecciones de nivel alto/bajo, rechazo de arranque con nivel bajo, respaldo manual Ariguanabo, reparto de caudales y presión, ciclo diario de 3 220 m³ y reinicio a medianoche).
- **1 prueba de integración** contra el broker real en `localhost:1883` (suscripción, recepción de telemetría, publicación de comandos y descarte de tópicos `/cmd`). Si el broker no está disponible, la prueba se omite sin fallar.

---

## Notas de diseño y alcance

- El **histórico es en memoria** (buffer circular por señal, ~1800 muestras; la gráfica muestra los últimos 180 s y los sparklines 60 s). No hay base de datos ni persistencia de configuración: al reiniciar la app se parte de cero y se recibe el último valor retenido del broker.
- La conexión MQTT es **sin autenticación ni TLS** (pensada para red local). Para producción conviene habilitar usuario/contraseña o TLS en el broker y en `MqttBus`.
- La UI está en español, con tema oscuro industrial; la gráfica de tendencia, los sparklines y el sinóptico se dibujan con `DrawingContext` (sin librerías externas de gráficos).
- La app se conecta automáticamente al broker configurado en la cabecera (por defecto `localhost:1883`) y permite Desconectar/Conectar en caliente.
- **Qué es real y qué es supuesto:** la topología (Rincón 5 / Ariguanabo → tanque apoyado → estación de bombeo → campus), los horarios típicos, la norma de 3 200 m³/día, la afectación a pisos superiores con nivel bajo y las causas de falla documentadas provienen de fuentes públicas; la capacidad de 3 000 m³, los caudales, el reparto por zonas, la histéresis y los umbrales de protección son **parámetros de simulación** detallados en [`docs/investigacion-uci.md`](docs/investigacion-uci.md).
- **No se simulan** fallas aleatorias de energía, averías de bombas/correas ni salideros del clorador; pueden reproducirse indirectamente con `stop` sobre la fuente o el bombeo para observar la evolución del tanque y la presión.
