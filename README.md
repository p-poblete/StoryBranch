# StoryBranch

Novela visual ramificada **en inglés** para practicar comprensión lectora (MCER B1–B2): lo que entiendes al leer cambia lo que puedes decidir.

Proyecto final de Desarrollo de Videojuegos (Proyecto 8, «Historias Ramificadas»). Contiene la temporada *REFLEJOS* (*Reflections*): tres episodios completos en segunda persona, ambientados en Los Ángeles entre 2030 y 2032. La documentación está en español.

## Capturas

![Menú principal](docs/capturas/01_menu.png)

![Respuesta correcta con la explicación y el fragmento del texto que la justifica](docs/capturas/08_feedback.png)

![Galería de finales descubiertos y bloqueados](docs/capturas/12_gallery.png)

No hay todavía una compilación descargable: para jugar, abre el proyecto en Unity o compílalo (ver abajo).

## Funciones principales

- Tres episodios (*The Yesterday Room*, *My Other Half* y *Aval*) con 54 escenas y 9 finales, tres por episodio.
- 38 preguntas de comprensión; en los puntos clave, la respuesta condiciona las ramas disponibles.
- Dificultad del texto B1 o B2 según tu desempeño, relectura con el pasaje clave resaltado y explicación tras cada pregunta.
- Glosario de 66 entradas, con coste en puntos de lectura.
- Lectura en voz alta con resaltado sincronizado.
- Registro de decisiones, galería de finales, 21 logros y panel de lectura B1/B2.
- Guardado local en SQLite; teclado y mando.

## Tecnologías

Unity 6000.6.0f1 y C#, historias en JSON, TextMesh Pro y Unity Test Framework. La voz está pregenerada con Python y Kokoro-82M.

## Requisitos y cómo jugar

- Windows 10/11 o Linux de 64 bits.
- Unity Hub con Unity 6000.6.0f1 (y el módulo de compilación de la plataforma de destino, si vas a compilar).

1. Clona el repositorio y abre la carpeta `StoryBranch/` desde Unity Hub.
2. Abre `Assets/Scenes/StoryBranch.unity` y pulsa **Play**.

El [manual de usuario](docs/latex/manual_usuario.pdf) explica los controles y las pantallas.

## Desarrollo

Las herramientas están en el menú **StoryBranch** del editor y también por línea de comandos:

```bash
U=~/Unity/Hub/Editor/6000.6.0f1/Editor/Unity
cd StoryBranch
# Preparar (TMP, escena, nombre del producto): solo la primera vez
$U -batchmode -quit -projectPath . -executeMethod StoryBranch.EditorTools.ProjectSetup.Run
# Compilación para Linux y recorrido con capturas
$U -batchmode -projectPath . -executeMethod StoryBranch.EditorTools.BuildTools.BuildLinux
./Builds/Linux/StoryBranch.x86_64 -screen-fullscreen 0 -capturas /tmp/capturas
```

Si cambias el texto de una escena, vuelve a generar su audio con [`tools/generar_voz.py`](tools/generar_voz.py) (Python 3.12; instrucciones en el propio archivo).

### Publicar una compilación

1. Compila con **StoryBranch ▸ Compilar para Windows** o **Compilar para Linux**; la salida queda en `StoryBranch/Builds/`, que no se versiona.
2. Comprime la carpeta completa de cada plataforma (no solo el ejecutable).
3. En GitHub, **Releases ▸ Draft a new release**, crea una etiqueta (por ejemplo, `v1.0.0`) y adjunta los `.zip`.

## Tests

60 pruebas EditMode, validación del contenido y 18 rutas de referencia (desde `StoryBranch/`, con `U` definida arriba):

```bash
$U -batchmode -projectPath . -runTests -testPlatform EditMode -testResults /tmp/resultados.xml
$U -batchmode -projectPath . -executeMethod StoryBranch.EditorTools.StoryValidator.RunBatch -logFile -
$U -batchmode -projectPath . -executeMethod StoryBranch.EditorTools.RouteSimulator.RunAll -logFile -
```

## Estructura

| Ruta | Contenido |
|---|---|
| `StoryBranch/` | Proyecto Unity (código, historias, assets y pruebas) |
| `tools/` | Generador de la narración |
| `diseno-narrativo/` | Docs 01–05 originales (.docx) |
| [`docs/referencia/`](docs/referencia/) | Los mismos docs en Markdown, para buscar con `rg` |
| [`docs/enunciado/`](docs/enunciado/) | Enunciado del proyecto (15 requisitos) |
| [`docs/resumen-historia.md`](docs/resumen-historia.md) | Resumen de la historia y personajes |
| [`docs/diseno-tecnico.md`](docs/diseno-tecnico.md) | Arquitectura, esquema JSON y cobertura de R1–R15 |
| [`docs/plan-equipo.md`](docs/plan-equipo.md) | Roles, fases y riesgos |
| [`docs/direccion-grafica.md`](docs/direccion-grafica.md) | Propuesta visual previa (el juego usa pixel art lofi) |
| [`docs/avance-proyecto-2026-11-18.pdf`](docs/avance-proyecto-2026-11-18.pdf) | Avance del 18/11/2026 (estado de esa fecha) |
| `docs/latex/` | [Manual de usuario](docs/latex/manual_usuario.pdf) y [memoria técnica](docs/latex/memoria_tecnica.pdf), con su fuente |
| `docs/capturas/` | Capturas de la interfaz |

## Créditos

Equipo (según la memoria técnica):

- Davis Yovanny Aarapa Chua
- Angelica Valeria Castillo Tovar
- Piero Fabricio Poblete Andia

El historial de Git incluye además contribuciones de `LenzG-alt`.

| Recurso | Obra y autor | Licencia |
|---|---|---|
| Música del menú | [Ambient Relaxing Loop](https://opengameart.org/content/ambient-relaxing-loop), isaiah658 | CC0 |
| Música del episodio 1 | [At the end of hope](https://opengameart.org/content/at-the-end-of-hope), Emma_MA | CC0 |
| Música del episodio 2 | [Chill lofi inspired, loop edit](https://opengameart.org/content/chill-lofi-inspired-loop-edit), omfgdude y qubodup | CC0 |
| Música del episodio 3 | [Contemplation](https://opengameart.org/content/contemplation-0), Joth (adaptada para hacer bucle) | CC0 |
| Voz | Kokoro-82M, `af_heart` | Apache 2.0 (modelo) |
| Fuentes | [Atkinson Hyperlegible](https://fonts.google.com/specimen/Atkinson+Hyperlegible) (Braille Institute), [Gelasio](https://fonts.google.com/specimen/Gelasio) (The Gelasio Project Authors) y Liberation Sans (TextMesh Pro) | OFL 1.1 |

El repositorio no documenta el origen ni la licencia de los fondos y personajes en pixel art. No hay un archivo `LICENSE` para el proyecto en su conjunto.
