# StoryBranch: plan de trabajo (3 integrantes)

> La fecha de entrega todavía no está fijada. Las fases se cuentan en semanas desde el 18/11/2026 y hay que ajustarlas cuando el docente la confirme.

## Roles

| Rol | Responsable | Se encarga de |
|---|---|---|
| **A · Motor y sistemas** | _(por asignar)_ | Motor, guardado (y SQLite si se hace), TTS, logros, validador y simulador de rutas, compilaciones |
| **B · Contenido narrativo** | _(por asignar)_ | Revisión de estilo de los tres guiones **en inglés** (B1 y B2), epílogos y glosario, todo en JSON |
| **C · Comprensión e interfaz** | _(por asignar)_ | Probar las 38 preguntas con estudiantes B1–B2, dirección gráfica (`direccion-grafica.md`), arte, presentación y pruebas con mando |

Las tres personas escriben en JSON con el mismo esquema (`docs/diseno-tecnico.md` §3). Antes de cada entrega se ejecutan las pruebas (Window ▸ General ▸ Test Runner, o `-runTests`), **StoryBranch ▸ Validar historias** y **Simular rutas**. Los tres episodios están completos (18/11/2026); el contenido ahora se revisa, no se escribe desde cero.

## Fases

| Semana | Objetivo | A · Motor | B · Contenido | C · Comprensión e interfaz |
|---|---|---|---|---|
| **1** (18–24 nov) | Revisión del contenido completo | Repositorio Git. Revisión de la base | Lectura completa de E1–E3 y corrección de estilo | Decidir la dirección gráfica. Prueba con mando real |
| **2** (25 nov–1 dic) | Dirección gráfica | Color y tema por episodio en la interfaz | Revisar las versiones B2 y el glosario | Maqueta de E1-01 y fondos |
| **3** (2–8 dic) | Arte y logros completos | Los 19 logros con nombre del doc 05 | Ajustes según las pruebas con lectores | Arte completo, sonido y pulido de la interfaz |
| **4** (9–15 dic) | Pulido y entrega | SQLite si da el tiempo. Compilación final para Windows y Linux | Revisión final (inglés estadounidense, nivel B1–B2) | Pruebas con usuarios, capturas, informe y vídeo |

## Definición de «terminado» por episodio

- Pasa el validador sin errores y las pruebas siguen en verde.
- El simulador llega a los 3 finales por las rutas del doc 03.
- Todas las preguntas tienen su fragmento justificativo citado del texto que se ve en pantalla.
- Hay al menos una pregunta llave que cambia las opciones de una bifurcación.
- Se puede jugar completo solo con teclado y solo con mando.

## Riesgos

| Riesgo | Mitigación |
|---|---|
| Los textos en inglés no los ha revisado un hablante nativo | Revisión de estilo en la semana 1 y pruebas con lectores B1–B2. Cualquier cambio de texto pasa por el validador, que comprueba las citas de las preguntas |
| La parte gráfica aún no tiene dirección | Ver `direccion-grafica.md`. La opción recomendada (pantalla negra con elementos de teléfono) casi no necesita arte |
| La narración debe coincidir con el texto | Voz única pregenerada con tiempos por palabra. Una prueba falla si un texto cambia sin regenerar su audio |
| SQLite necesita un plugin nativo | El guardado JSON versionado ya cumple R15. SQLite entra solo detrás de `ISaveStore` |
| Versión de Unity (6.6 instalada frente a 6.3 LTS sugerida) | Confirmar con el docente. El código no usa APIs exclusivas de la 6.6 |
| Cambios de diseño que rompen la coherencia de los docs 01–05 | Cualquier cambio de umbrales pasa por el simulador de rutas |
