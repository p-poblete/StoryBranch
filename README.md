# Proyecto final · StoryBranch (Proyecto 8, «Historias Ramificadas»)

Novela visual ramificada **en inglés** (comprensión lectora B1–B2). Su contenido es la temporada *REFLEJOS* (*Reflections*): tres episodios completos. La documentación está en español.

| Ruta | Contenido |
|---|---|
| `WhatsApp Image …jpeg` | Enunciado del proyecto (15 requisitos) |
| `diseno-narrativo/` | Docs 01–05 originales (.docx), copiados del zip |
| `docs/referencia/` | Los mismos docs en Markdown, para buscar con `rg` |
| `docs/resumen-historia.md` | Resumen de la historia y tabla de personajes |
| `docs/diseno-tecnico.md` | Arquitectura, esquema JSON y cobertura de R1–R15 |
| `docs/plan-equipo.md` | Roles, fases y riesgos |
| `docs/direccion-grafica.md`, `docs/maqueta-interfaz.html` | Propuestas visuales previas (el juego usa pixel art lofi) |
| `docs/latex/` | Manual de usuario y memoria técnica (PDF y fuente) |
| `docs/capturas/` | Recorrido automático de la interfaz |
| `StoryBranch/` | Proyecto Unity 6000.6.0f1 |

## Uso rápido

```bash
U=~/Unity/Hub/Editor/6000.6.0f1/Editor/Unity
cd StoryBranch
# Preparar (TMP, escena, nombre del producto): solo la primera vez
$U -batchmode -quit -projectPath . -executeMethod StoryBranch.EditorTools.ProjectSetup.Run
# Pruebas (60), validación del contenido y 18 rutas de referencia
$U -batchmode -projectPath . -runTests -testPlatform EditMode -testResults /tmp/resultados.xml
$U -batchmode -projectPath . -executeMethod StoryBranch.EditorTools.StoryValidator.RunBatch -logFile -
$U -batchmode -projectPath . -executeMethod StoryBranch.EditorTools.RouteSimulator.RunAll -logFile -
# Compilación para Linux y recorrido con capturas
$U -batchmode -projectPath . -executeMethod StoryBranch.EditorTools.BuildTools.BuildLinux
./Builds/Linux/StoryBranch.x86_64 -screen-fullscreen 0 -capturas /tmp/capturas
```

En el editor, abre `Assets/Scenes/StoryBranch.unity` y pulsa Play. Las mismas herramientas están en el menú **StoryBranch**.

La lectura en voz alta usa una sola voz pregenerada (Kokoro-82M, `af_heart`). Si cambias el texto de una escena, vuelve a generar su audio con `tools/generar_voz.py` (instrucciones en el propio archivo).
