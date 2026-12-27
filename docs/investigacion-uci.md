# Investigación: sistema de abastecimiento y bombeo de agua de la UCI

Nota de investigación para la adaptación de AquaSCADA al sistema real de bombeo de la
**Universidad de las Ciencias Informáticas (UCI, La Habana, Cuba)**. Se separan los **hechos
documentados** (con su fuente) de los **supuestos de simulación** usados donde no hay dato público.

Fecha de recopilación: **27 de diciembre de 2026**.

---

## 1. Resumen del sistema real

La UCI no potabiliza ni capta agua dentro del campus: **recibe agua de fuentes operadas por
Aguas de La Habana**, la acumula en un **tanque apoyado** y luego la **bombea al campus en
horarios programados**. La fuente principal es **El Rincón (pozo Rincón 5)**; cuando falla se
recurre a la **fuente alternativa de Ariguanabo**. Las interrupciones eléctricas, averías de
bombas, salideros en el clorador y condiciones meteorológicas son las causas habituales de
afectación. El consumo histórico supera la norma de **3 200 m³/día**.

```
Cuenca del Rincón / pozos Rincón 5 (principal) ─┐
Rincón 3 (aporta al sistema UCI y Oeste) ───────┤→ Tanque apoyado → Estación de bombeo → Campus
Fuente alternativa Ariguanabo (respaldo) ───────┘     (reserva)        (horarios)          (zonas/edificios)
```

---

## 2. Hechos documentados

### 2.1 Contexto y demanda

| Dato | Valor | Fuente |
|---|---|---|
| Ubicación | km 2½ Carretera a San Antonio de los Baños, Boyeros/La Lisa, La Habana | SciELO, *Arquitectura y Urbanismo* vol. XXXV n.º 3 (2014) |
| Superficie | 268 ha (el Plan General de 2010 trabajaba sobre 392 ha de área de estudio) | SciELO 2014; BAQ 2010 |
| Edificaciones | más de 150–160 | SciELO 2014 |
| Áreas verdes | ~49 % | SciELO 2014 |
| Población planificada | hasta 15 000 habitantes (10 000 estudiantes, 2 000 profesores, 3 000 trabajadores; 12 000 residentes) | BAQ 2010 |
| Consumo de agua | **sobrepasa lo normado de 3 200 m³/día** | SciELO 2014 |
| Electricidad | segundo consumidor del país tras Antillana de Acero (50–60 MW/día); 44 grupos electrógenos | SciELO 2014 |
| Curso 2026–2027 | inicio semipresencial y a distancia; presencialidad por semanas/quincenas y por años | Canal oficial @UCI_Cuba (ago–sep 2026) |

> El consumo de 3 200 m³/día es la referencia histórica publicada. Con el curso 2026–2027
> mayoritariamente no presencial, la demanda real puede ser menor; el simulador usa 3 200 m³/día
> como referencia normativa y de diseño.

### 2.2 Esquema de abasto del Plan General (BAQ 2010)

- «El abasto de agua, se toma de la **Cuenca del Rincón**, con la ayuda de una **subestación de
  bombeo** hasta llenar un **tanque en forma de hongo** desde el que se distribuye a través de una
  **estación de bombeo** a las diferentes zonas».
- La red contra incendios comparte corredores con la de abasto (hidrantes).
- El mismo documento, en el apartado de infraestructura técnica, menciona la Cuenca de Vento como
  fuente principal de la capital; la fuente operativa actual es El Rincón.
- Zonas: Docencia (25 ha), Residencia (48 ha, 4 zonas), Administrativa/Central (9 ha),
  Infraestructura Productiva (29 ha), Deportiva (12 ha), Verde (18 ha); tres complejos
  cocina-comedor (1000 comensales cada uno en la descripción inicial) y policlínico con
  hospitalización en la zona residencial.
- Barreras/afectaciones: los edificios residenciales tienen 3 y 4 plantas (los estudiantes se
  alojan en apartamentos compartidos por 8–12 personas).

### 2.3 Operación actual (comunicados oficiales @UCI_Cuba, 2025–2026)

- **Fuente principal: El Rincón.**
  - El **pozo Rincón 5** cuenta con una **bomba sumergible tipo bala**; cuando se avería se extrae y
    se repara en los talleres de Aguas de La Habana. Hay un **clorador** en Rincón 5 (se reportó un
    salidero en el clorador).
  - **Rincón 3** aporta al sistema «La UCI y Oeste»; Aguas de La Habana reporta cortes simultáneos
    en Rincón 3 y 5 por falta de fluido eléctrico.
  - Afectaciones recurrentes: transformador dañado, voltaje inestable en la zona, disparos
    eléctricos por inclemencias del tiempo, **panel de control de las bombas dañado** (requiere
    operarios de Aguas de La Habana).
  - En diciembre de 2026 se reporta el montaje del **equipo número 5** que abastece a la UCI, en el
    marco del programa de abasto de agua en Boyeros.
- **Fuente alternativa: Ariguanabo.**
  - Se usa cuando Rincón 5 no puede bombear; se reportan fallas en las **correas de la bomba**.
  - Los comunicados la llaman «fuente alternativa de Ariguanabo» y «fuerte alternativa».
- **Tanque apoyado.**
  - Recibe el agua de las fuentes y debe **acumular niveles** para poder bombear al campus.
  - Si no alcanza «los niveles requeridos» no hay servicio; si está bajo, el agua **no llega a los
    pisos superiores (3.º, 4.º y 5.º)**, y se pide solidaridad con los pisos bajos.
  - Cuando alcanza un nivel alto se hace un **bombeo extra** para evitar pérdida de agua (p. ej.
    de 1:30 a.m. a 2:30 a.m.).
- **Horarios de bombeo hacia el campus** (comunicados 2025–2026; el horario «habitual» se ajusta
  según reservas y electricidad):
  - Mañana: desde las 6:00–7:00 a.m., duración típica hasta 8:30 a.m. (≈ 2–2,5 h).
  - Tarde/noche: inicio entre 4:45 p.m. y 7:00 p.m., duración de 1 a 3 h (habitualmente hasta
    las 9:00 p.m.); también se anuncian servicios de 6:30 p.m. a 9:00 p.m.
  - Noche: bombeo a las 10:00 p.m., duración aproximada de 1 h (o menos si el nivel es bajo).
  - La duración se recorta según el nivel del tanque; con reservas para ~1 h se avisa que el agua
    puede no alcanzar los pisos superiores.
- **Puntos de agua con pipa** cuando falla el bombeo: Esquina de la Panadería, Cisterna del
  Complejo de Comedores 2 y Hospital. Se garantiza el abastecimiento de los tanques de los
  edificios de estudiantes.
- **Fuentes de Aguas de La Habana** mencionadas en prensa (dic 2026): Cuenca Sur, Ariguanabo,
  Cosculluela y Vento.
- El canal FEU-UCI replica avisos: «ya se está recibiendo agua en nuestro tanque apoyado desde la
  fuente de abasto, lo que nos permite retomar los horarios…».

### 2.4 Automatización existente (tesis UCI 2024)

- Título localizado: **«Sistema automatizado para la gestión y monitoreo del …»**, autor
  **Carlos Adrián Burley Ross**, 2024, repositorio UCI (`TD_FTI_030_2024.pdf`).
- Fragmentos indexados: «Sistema de gestión para la distribución automática del bombeo de agua en
  la UCI»; «Permite mostrar y registrar en tiempo real el nivel de llenado del tanque de agua»;
  «Tanque Usuario»; la gestión del bombeo en la UCI «se caracteriza por una metodología
  principalmente manual»; se menciona la «estación de bombeo de la Universidad de Ciencias
  Informáticas».
- **Limitación:** el PDF completo no pudo descargarse (el servidor `repositorio.uci.cu` no era
  accesible el 27-dic-2026); solo se dispone de metadatos y fragmentos de resultados de búsqueda.
  No se usan datos cuantitativos no verificados de esa tesis.

### 2.5 Otras fuentes consultadas

- González Milián, Rodríguez García, Llovet Salazar, González Couret, «Por una Universidad de las
  Ciencias Informáticas más sustentable», *Arquitectura y Urbanismo*, vol. XXXV, n.º 3, 2014,
  pp. 104–113 (SciELO). Propone programas de ahorro, inodoros de descarga reducida, sistemas
  automatizados de control de agua desarrollados por estudiantes, riego por goteo, captación
  pluvial y molinos de viento para bombeo.
- Cortiñas Abrahantes & Morales Avilés, «Plan General de la Universidad de las Ciencias
  Informáticas (UCI)», BAQ 2010, categoría Diseño Urbano y Arquitectura del Paisaje, Cuba
  (consultado vía Archivo BAQ / Wayback Machine).
- Canal oficial @UCI_Cuba en Telegram (comunicados de agua de 2025 y 2026).
- @feu_uci en Telegram; Aguas de La Habana (@ahabanaoficial); Presidencia y Juventud Rebelde
  (3-dic-2026, recorrido de Díaz-Canel por Boyeros).
- Dialnet: «Bases para implementación de IoT en la UCI, orientada a la protección del…» (2020),
  citado como antecedente de IoT en la universidad (no consultado a texto completo).

---

## 3. Supuestos de simulación (AquaSCADA · Bombeo UCI)

Los siguientes valores **no están publicados** y son parámetros de ingeniería del simulador para
que la dinámica sea coherente con los hechos anteriores:

| Parámetro | Valor simulado | Justificación |
|---|---|---|
| Capacidad del tanque apoyado | **3 000 m³** | Permite acumular el bloque vespertino (4 h × 460 m³/h = 1 840 m³) más reserva nocturna; el volumen real no se publica. |
| Caudal Rincón 5 | **300 m³/h** | Fuente principal; caudal ficticio de una bomba sumergible de pozo. |
| Caudal Ariguanabo | **180 m³/h** | Fuente alternativa de menor capacidad. |
| Caudal estación de bombeo al campus | **460 m³/h** | 7 h/día de ventanas × 460 = **3 220 m³/día**, alineado con la norma de 3 200 m³/día. |
| Reparto por zonas | Residencias 45 %, Docencia 25 %, Comedores/Servicios 20 %, Hospital 10 % | Reparto supuesto; las residencias concentran la mayor población. |
| Ventanas de bombeo | 06:30–08:30, 17:00–21:00, 22:00–23:00 (7 h/día) | Horarios típicos reconstruidos de los comunicados oficiales. |
| Nivel objetivo de llenado | 85 % (ajustable 40–95 %) | Deja margen para el bombeo sin rebose. |
| Histéresis de llenado | 5 % (Rincón 5 arranca a ≤ objetivo − 5 % y se detiene al alcanzar el objetivo) | Evita arranques/paros frecuentes. |
| Protección de nivel alto | 97 % | Evita rebose del tanque. |
| Protección de nivel bajo | arranque bloqueado ≤ 15 %; paro automático ≤ 8 % | Evita marcha en seco de la estación de bombeo. |
| Presión de red | ~3,0 bar con tanque alto; cae por debajo de 2,0 bar si el nivel baja de ~26 % | Explica la afectación a pisos superiores con niveles bajos. |
| Corrientes de motor | Rincón 5 ~146 A, Ariguanabo ~92 A, Bombeo ~132 A | Valores ficticios coherentes con bombas industriales de 380 V. |
| Calidad del agua | pH 7,2–7,5; turbidez 0,24–0,53 NTU; cloro 0,48–0,76 mg/L; temp. 25,9–28,5 °C; conductividad 527–593 µS/cm | Valores dentro de rangos normales de agua potable; no se publican analíticas de la UCI. |
| Reloj y aceleración | Inicio 16:40; `--speed 60` (1 s real = 1 min simulado; día simulado = 24 min) | Permite ver la ventana de las 17:00 en ~20 s y un ciclo diario completo en 24 min. |

### Qué se simula y qué no

- **Se simula:** dos fuentes (Rincón 5 con llenado automático por nivel objetivo e histéresis;
  Ariguanabo de respaldo manual), tanque apoyado con nivel/volumen, estación de bombeo con
  programa horario, presión dependiente del nivel, caudales por zona, acumulado diario de bombeo,
  protecciones por nivel alto/bajo y calidad del agua. Los comandos MQTT permiten marcha/paro,
  reactivar automatismos y fijar el nivel objetivo.
- **No se simula:** Rincón 3 como entrada independiente (se documenta como aporte externo al
  sistema UCI/Oeste), cortes eléctricos aleatorios, averías de bomba/correas, salideros del
  clorador, puntos de pipa ni la distribución fina por edificio. La app es de supervisión y
  control; no sustituye el sistema real de Aguas de La Habana.
- Los avisos de «falla» pueden reproducirse indirectamente deteniendo fuentes o el bombeo y
  observando la reacción del tanque; no hay inyección automática de fallas para que las pruebas
  sean deterministas.

---

## 4. Enlaces

- Artículo SciELO 2014: https://scielo.sld.cu/scielo.php?script=sci_arttext&pid=S1815-58982014000300010 (PDF `au08314.pdf`)
- Plan General BAQ 2010: https://arquitecturapanamericana.com/plan-general-de-la-universidad-de-las-ciencias-informaticas-uci/ (copia: https://web.archive.org/web/20220516215955/https://arquitecturapanamericana.com/plan-general-de-la-universidad-de-las-ciencias-informaticas-uci/)
- Canal oficial UCI: https://t.me/s/UCI_Cuba
- FEU-UCI: https://t.me/s/feu_uci
- Tesis 2024 (no descargada): https://repositorio.uci.cu/bitstream/123456789/10905/1/TD_FTI_030_2024.pdf
- Boyeros / equipo n.º 5 (dic 2026): https://www.presidencia.gob.cu/es/noticias/diaz-canel-chequea-en-boyeros-la-marcha-del-programa-de-abasto-de-agua-en-la-habana/
- Aguas de La Habana: https://t.me/s/ahabanaoficial
