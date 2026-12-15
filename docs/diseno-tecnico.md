# StoryBranch: diseño técnico

Este documento traduce el diseño narrativo de *REFLEJOS* (docs 01–05) a la arquitectura de Unity y cubre los 15 requisitos funcionales del enunciado.

- **Motor:** Unity 6000.6.0f1, que es el que está instalado. El enunciado sugiere 6000.3 LTS; hay que confirmar con el docente si se acepta la 6.6.
- **Idioma del juego:** inglés (textos, preguntas, interfaz y glosario). La documentación y los comentarios del código están en español.
- **Proyecto:** `Final/StoryBranch/`.

| Ensamblado | Carpeta | Contenido |
|---|---|---|
| `StoryBranch` | `Assets/Scripts` | Datos, motor, sistemas, guardado e interfaz |
| `StoryBranch.Editor` | `Assets/Editor` | Validador, simulador de rutas, preparación y compilación |
| `StoryBranch.Tests` | `Assets/Tests/EditMode` | 60 pruebas NUnit |
| Contenido | `Assets/Resources/Historias/*.json` | Un archivo por episodio |

## 1. Decisiones que cambian los documentos narrativos

| # | Decisión | Motivo | Qué hay que actualizar |
|---|---|---|---|
| D0 | **El juego está en inglés.** Las reglas de español de EE. UU. (doc 01 §3.3) pasan a ser reglas de inglés estadounidense. | El enunciado pide comprensión lectora en inglés (B1–B2). | Los «puntos ELE» de los docs 01–04 se sustituyen por objetivos de inglés (ver `resumen-historia.md`). Hay que reescribir en inglés las 38 preguntas del doc 04. |
| D1 | **Las preguntas sí condicionan ramas en los puntos clave.** El doc 04 (§3.3) dice que ninguna puerta depende de aciertos. | Los requisitos R3 y R4 lo exigen. | Marcar en el doc 04 las preguntas «llave». Hay una por episodio: **E1-08** (quien malinterpreta el aviso no ve «Delete Yesterday»), **E2-09** (quien malinterpreta el mensaje de Lucía llega tarde al café) y **E3-05** (quien malinterpreta el cartel de la cámara no ve «Ask Marta to wait outside»). |
| D2 | **Cada escena tiene texto B1 y B2.** | R7: dificultad dinámica léxica y sintáctica. | Si falta B2, el juego usa B1 y el validador lo avisa. |
| D3 | **Contenido en JSON**, no en ScriptableObjects. | Se edita sin abrir Unity, se compara en Git y se valida automáticamente. | Ninguno. |
| D4 | **Guardado en un archivo SQLite versionado con copia de respaldo** (`SqliteSaveStore`, formato escrito a mano en `MiniSqlite`). JSON queda como respaldo detrás de `ISaveStore`. | Cumple la persistencia sugerida sin plugin nativo. | Ninguno. |
| D5 | **Cada pregunta cita literalmente el texto de su escena** (`fragments`, uno por nivel). | R10, y porque a los estudiantes se les evalúa lo que leen en pantalla, no el árbol de diseño. | Lo comprueba el validador. |
| D6 | **Las señales ocultas se descubren pulsando su frase en el texto** (`signal` y `signalText`). | Convierte la lectura atenta en exploración (doc 01 §2.3) y alimenta «Season Detective». | Ninguno: las cinco están colocadas (E1-01, E1-02, E2-03, E2-07, E3-01). |
| D7 | **Las preguntas de los finales se responden antes de la pantalla final** (E1-10 … E3-13). | El doc 04 asigna una pregunta a cada epílogo. | Ninguno. |
| D8 | **Los matices del doc 05 §3.3 son nodos finales distintos con el mismo `endingId`** (E1-11b, E2-12b, E3-11b, E3-12b). | Cambia el epílogo sin crear un décimo final. La galería y los logros siguen contando 9. | Ninguno. |
| D9 | **«Clean Reading» cuenta las preguntas del recorrido**, no todas las del episodio. | Cada ruta ve preguntas distintas (variantes y epílogos), así que «todas» era imposible. | Ajustar la descripción del logro en el doc 05. |

## 2. Arquitectura

```
Datos (JSON)            Núcleo                              Observadores (patrón Observer)
─────────────           ───────────────────────────         ─────────────────────────────
EpisodeData  ──carga──▶ StoryEngine                         EndingCollection   (R11)
 nodes                   ├─ StoryStateMachine ──eventos───▶ ScoreKeeper        (R11)
 choices                 │   Idle/Reading/Question/          AchievementTracker (R12)
 questions               │   Feedback/Choice/Ending          DecisionLog        (R13)
 endings                 ├─ VariableStore (topes)            ComprehensionModel (R6/R7)
 glossary                ├─ ConditionEvaluator               GlossaryService    (R8)
                         └─ StoryEvents (bus)  ◀──────────── SignalTracker, UI
GameSession (raíz de composición) · SaveService + ISaveStore (R15) · Narration + ReadAlong (R9)
```

- **StoryEvents** es el bus de eventos. El motor no conoce los finales coleccionables, los logros, la puntuación ni la interfaz.
- **StoryStateMachine** usa el patrón State, con una clase por estado; cada estado rechaza las acciones que no le corresponden. Transiciones:
  - `Reading` → `Question`, `Choice`, `Reading` (texto lineal) o `Ending`.
  - `Question` → `Feedback`.
  - `Feedback` → `Reading` (relectura tras el primer fallo) o sigue la historia.
  - Las opciones con `stay` (repetibles) vuelven a `Choice` sin volver a entrar al nodo.
- **Nodos `corte`:** evalúan sus puertas en orden y siguen por la primera que se cumple («estado contra menú», doc 03).
- **Robustez del motor:**
  - Si un nodo no existe o una decisión se queda sin opciones, el motor marca `IsStuck` y la interfaz ofrece volver al menú en lugar de bloquearse.
  - Una cadena de cortes de más de 32 pasos lanza una excepción, porque indica un ciclo.

## 3. Esquema del contenido (`Resources/Historias/<id>.json`)

```jsonc
{
  "id": "e1", "contentVersion": 2, "language": "en",
  "title": "The Yesterday Room", "startNode": "E1-01",
  "variables": [ { "name": "nostalgia", "label": "Nostalgia", "min": 0, "max": 10, "initial": 0, "visible": true, "decimals": 0 } ],
  "nodes": [ {
    "id": "E1-06", "type": "decision",            // texto | decision | corte | final
    "heading": "Wednesday night · The edges",
    "texts": [ { "level": "B1", "body": "…" }, { "level": "B2", "body": "…" } ],
    "questionId": "E1-06",
    "onEnter": [ { "variable": "recuerdos_perdidos", "delta": 1 },      // reglas que cobran solas
                 { "variable": "vinculo_sol", "delta": 1,                 // efecto condicional: solo se aplica
                   "conditions": [ { "variable": "soledad", "op": ">=", "value": 6 } ] } ],  // si se cumplen todas
    "choices": [ {
      "id": "extra", "text": "One more session", "stay": true, "maxUses": 3, "quality": -2,
      "conditions": [], "effects": [ { "variable": "nostalgia", "delta": 2 } ],
      "requiresQuestion": "", "questionGate": "any"                    // any | correct | wrong
    } ],
    "next": "", "gates": [ { "next": "E1-12", "conditions": [ … ] } ],
    "endingId": "", "signal": 1, "signalText": "a pilot program for citizen ratings"
  } ],
  "questions": [ { "id": "E1-01", "type": "Literal", "level": "B1", "prompt": "…",
                   "options": ["…"], "correct": 1, "explanation": "…",
                   "fragments": [ { "level": "B1", "body": "cita literal" }, { "level": "B2", "body": "…" } ] } ],
  "endings": [ { "id": "e1_agridulce", "title": "What Remained", "tone": "agridulce", "summary": "…" } ],
  "glossary": [ { "word": "land", "forms": ["lands", "landed", "landing"], "definition": "…", "translation": "aterrizar", "cost": 2, "level": "B1" } ],
  "score": { "label": "…", "terms": [ { "variable": "confianza_elena", "weight": 10, "reference": 0 } ] }
}
```

**Reglas del contenido.** El validador hace que cada una se cumpla.

1. **Errores (impiden publicar):**
   - IDs repetidos.
   - Enlaces rotos.
   - Variables sin declarar.
   - Operadores o `questionGate` desconocidos.
   - Nodos inalcanzables o que no llevan a ningún final.
   - Decisiones sin una salida incondicional.
   - Opciones repetibles sin `maxUses`.
   - Textos con `<` o `>`, que la interfaz interpretaría como etiquetas.
   - Preguntas sin explicación o con un fragmento que no aparece literalmente en el texto de su nivel.
   - Señales cuyo `signalText` no está en el texto.
   - Glosario sin definición.
2. **Avisos:**
   - Escenas sin versión B2.
   - Entradas de glosario sin traducción o que no aparecen en ningún texto.
   - Preguntas llave sin opción `wrong`.
3. **`contentVersion`:** se sube cuando un cambio invalida las partidas guardadas, por ejemplo al renombrar nodos. Una partida incompatible deja de ofrecerse en «Continue».

## 4. Requisitos funcionales

| R | Requisito | Cómo se cumple | Estado |
|---|---|---|---|
| 1 | Motor sobre máquina de estados | `StoryStateMachine` y nodos de tipo texto, decisión, corte y final | ✅ |
| 2 | 3 historias completas | `e1.json`, `e2.json` y `e3.json`: 54 nodos, 38 preguntas, 9 finales (con 4 matices) y 66 entradas de glosario, todo en B1 y B2 | ✅ (18 rutas de referencia verificadas) |
| 3 | Preguntas que condicionan ramas | `requiresQuestion` y `questionGate` | ✅ |
| 4 | Una lectura errónea lleva a una rama subóptima | Una pregunta llave por episodio (D1). Si fallas E1-08, E2-09 o E3-05, la opción buena desaparece y la que aparece lleva a un final peor | ✅ (probado en las 3) |
| 5 | Banco por nivel MCER | Textos, preguntas, fragmentos y glosario etiquetados B1/B2 | ✅ |
| 6 | Modelo de dominio | `ComprehensionModel`: media móvil por nivel. Con dominio bajo da más apoyo: el glosario cuesta la mitad y en la relectura se resalta el pasaje | ✅ |
| 7 | Dificultad dinámica | Pasa a B2 con dominio ≥ 0,7 tras 3 preguntas B1, y vuelve a B1 con < 0,4 en B2. El nivel se fija al entrar en cada escena | ✅ |
| 8 | Consulta de palabras con costo | Clic en la palabra o lista del glosario (con mando). Reconoce formas flexionadas y expresiones con palabras intercaladas (*left you on read*). Muestra la traducción al español | ✅ |
| 9 | TTS con resaltado sincronizado | Una sola voz neuronal (Kokoro-82M `af_heart`, Apache 2.0), pregenerada con `tools/generar_voz.py` e incluida en el juego. `Narration` carga el audio y `ReadAlong` resalta según la posición real de reproducción. Velocidad (sin cambiar el tono) y volumen ajustables | ✅ |
| 10 | Retroalimentación con referencia al texto | Explicación y escena completa con el fragmento resaltado | ✅ |
| 11 | Finales coleccionables y puntuación con Observer | `EndingCollection` y `ScoreKeeper` (fórmulas del doc 05 §4.2) | ✅ |
| 12 | Logros compuestos y panel MCER | Logros generados por episodio (finales, todos los finales, lectura limpia, sin diccionario) y de temporada (señales). Panel B1/B2 | ✅ 21 logros. Los 19 con nombre propio del doc 05 son una mejora opcional |
| 13 | Registro visible de decisiones | `DecisionLog`: opciones, cambios visibles, reglas que cobran solas, qué variable decidió cada corte y preguntas | ✅ |
| 14 | Menús con teclado y mando | Selección de historia (con confirmación si hay una en curso), galería, logros, opciones y pausa. Escape/B para volver, PgUp/PgDn o stick derecho para desplazar, foco conservado tras opciones repetibles | ✅ |
| 15 | Guardado versionado | `SaveData.version` con migraciones, escritura atómica con `.bak`, `contentVersion` por partida e intentos de pregunta guardados | ✅ |

### Cómo se implementan las mecánicas de cada episodio

| Episodio | Mecánica (doc 03) | Implementación en JSON |
|---|---|---|
| E1 | Maratón de sesiones (×3) y drenaje nocturno | Opción repetible `extra` con `maxUses: 3`; `onEnter` +1 a `recuerdos_perdidos` en E1-05 y E1-06 |
| E1 | Tres puertas del jueves y recaída | Cortes E1-08 y E1-09c. Borrar Ayer con confianza < 6 lleva al matiz E1-11b |
| E2 | Aceleración por soledad | Cada subida de `vinculo_sol` lleva un +1 condicional (`soledad ≥ 6`) que se evalúa antes del resto de efectos |
| E2 | Instalación forzada suave | `cerrar` (repetible ×2) y `cerrar_otra`, que lleva a E2-01b, donde Sol se instala sola |
| E2 | Aceptación anticipada de «Total Bond» | Opción `aceptar_ya` con `vinculo_sol ≥ 8` en E2-06. El corte E2-10 manda a E2-10t (solo confirma) |
| E2 | Desinstalar siempre disponible | E2-10u evalúa `vinculo_real ≥ 5`: agridulce E2-11, o recaída E2-12b |
| E3 | Los veinte clics | `clic` (+0,5 conformidad, +0,02 aval, ×20) y `cinco` (×4), con contador oculto `clics` ≤ 20 |
| E3 | Caída scripted de Marta (4,4 → 3,4) | `onEnter` en E3-06 (−0,2), E3-08 (−0,4) y E3-09 (−0,4) |
| E3 | Corte del día 7 | `onEnter` condicional en E3-10: bandera de asociación (−0,4) y ajuste de red (conformidad ≥ 8: Marta 3,1 y aval 4,9). Puertas por banda: E3-10n (negro), E3-10m (empujón) y E3-10c (denegación) |
| E3 | Matices «a medias» y «amargo» | E3-10f (Marta ≥ 4,0) y E3-10b (Marta < 3,2) eligen el nodo final |

## 5. Puntuación y evaluación

- **Saldo por episodio (doc 05):**
  - E1: `10·confianza_elena − 5·recuerdos_perdidos`.
  - E2: `10·vínculo_real − 5·vínculo_sol`.
  - E3: `100·(aval−4,5) − 100·(4,4−marta)`.
- **Puntos de lectura** (moneda del glosario): se empieza con 20, se gana +10 por acierto al primer intento y +5 tras releer, y se gasta el `cost` de cada consulta.
- **Preguntas (doc 04 §3.3):** el primer fallo lleva a releer la escena con la pregunta visible. El segundo intento cierra la pregunta y muestra la explicación. Los intentos se guardan, así que salir del juego no da un intento extra.

## 6. Guardado (R15)

Se guarda en `persistentDataPath/storybranch_save.sqlite`, con `storybranch_save.sqlite.bak` como respaldo. La tabla `save` tiene una fila con la versión y este JSON:

```jsonc
{ "version": 1, "hasCurrent": true,
  "current": { "episodeId": "e1", "contentVersion": 2, "nodeId": "E1-06", "level": "B1",
               "vars": [...], "questions": [...], "attempts": [...], "choiceUses": [...], "log": [...], "runLookups": 0 },
  "unlockedEndings": [...], "achievements": [...], "bestScores": [...], "foundSignals": [1, 2],
  "mastery": { "b1": 0.62, "b2": 0.5, "answeredB1": 4, "answeredB2": 0, "textLevel": "B1" },
  "readingPoints": 45, "options": { "readAloud": false, "speechRate": 1.0, "textSize": 30 } }
```

- **Cuándo se guarda:** al entrar en una escena, tras cada opción, al responder, al consultar el glosario, al descubrir una señal y al llegar a un final (en ese momento la partida deja de estar en curso).
- **Recuperación:** si el archivo principal está dañado, se carga el `.bak`. Si los dos fallan, se empieza de cero con un aviso en el registro.

## 7. Limitaciones conocidas

- **TTS:** la narración está pregenerada. Si cambia el texto de una escena, hay que ejecutar `tools/generar_voz.py` (la prueba `NarrationMatchesEveryScene` lo avisa).
- **Logros:** hay 21, generados a partir de los episodios. Los 19 con nombre propio del doc 05 (por ejemplo «La misma habitación») son una mejora opcional.
- **Contenido:** los tres episodios están completos y verificados. Conviene una revisión de estilo por una persona con inglés nativo o C1 y pruebas con estudiantes B1–B2 reales.
- **Mecánicas simplificadas:** en E3 los veinte clics se aceptan de uno en uno o de cinco en cinco, en una sola escena. En E2 la «instalación forzada» son tres cierres seguidos del anuncio, no tres noches con escenas propias.

## 8. Verificación

```
U=~/Unity/Hub/Editor/6000.6.0f1/Editor/Unity
$U -batchmode -projectPath StoryBranch -runTests -testPlatform EditMode -testResults /tmp/resultados.xml
$U -batchmode -projectPath StoryBranch -executeMethod StoryBranch.EditorTools.StoryValidator.RunBatch -logFile -
$U -batchmode -projectPath StoryBranch -executeMethod StoryBranch.EditorTools.RouteSimulator.RunAll -logFile -
```

Las 60 pruebas cubren:

- variables, condiciones, puertas y opciones repetibles;
- la ruta de lectura errónea;
- reanudar después de una relectura;
- que el guardado no vuelva a cobrar los efectos de entrada de una escena;
- la invalidación por `contentVersion` y la recuperación desde `.bak`;
- la escritura atómica;
- el modelo de dominio, el glosario (formas y expresiones) y las señales;
- los efectos condicionales y las preguntas en los finales;
- los logros compuestos, el resaltado según la posición del audio y la narración de cada escena;
- la validación del contenido real;
- las 18 rutas de referencia del doc 03 (5 de E1, 5 de E2 y 8 de E3), incluidas las tres lecturas erróneas, las variantes de cada final y guardar y reanudar en cada episodio.

## 9. Música y créditos

`StoryBranchApp.Music.cs` reproduce en bucle un tema para los menús y uno por episodio (`Resources/Music/<id>.ogg`), con fundido al cambiar. Baja sola mientras suena la lectura en voz alta. El volumen se ajusta en Options.

| Archivo | Obra y autor (OpenGameArt) | Licencia |
|---|---|---|
| `menu.ogg` | [Ambient Relaxing Loop](https://opengameart.org/content/ambient-relaxing-loop), isaiah658 | CC0 |
| `e1.ogg` | [At the end of hope](https://opengameart.org/content/at-the-end-of-hope), Emma_MA | CC0 |
| `e2.ogg` | [Chill lofi inspired, loop edit](https://opengameart.org/content/chill-lofi-inspired-loop-edit), omfgdude y qubodup | CC0 |
| `e3.ogg` | [Contemplation](https://opengameart.org/content/contemplation-0), Joth (adaptada para que haga bucle) | CC0 |
| `Narration/*.ogg` | Voz Kokoro-82M `af_heart` | Apache 2.0 (modelo) |
| `Fonts/AtkinsonHyperlegible.ttf` | [Atkinson Hyperlegible](https://fonts.google.com/specimen/Atkinson+Hyperlegible), Braille Institute | OFL 1.1 |
| `Fonts/Gelasio.ttf` | [Gelasio](https://fonts.google.com/specimen/Gelasio), The Gelasio Project Authors | OFL 1.1 |
