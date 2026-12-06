using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace StoryBranch.EditorTools
{
    /// <summary>Juega sin interfaz las rutas de referencia del doc 03 (tablas 6 y 7) y comprueba
    /// que cada una llegue a su final con las variables esperadas. También prueba guardar y reanudar.</summary>
    public static class RouteSimulator
    {
        public class MemoryStore : ISaveStore
        {
            public string Payload;
            public bool Exists => Payload != null;
            public string Read() => Payload;
            public string Backup;
            public string ReadBackup() => Backup;
            public void Write(string payload)
            {
                Backup = Payload;
                Payload = payload;
            }
            public void Delete() => Payload = Backup = null;
        }

        public class Route
        {
            public string Name;
            public string Episode;
            public Dictionary<string, string[]> Choices = new();
            public HashSet<string> WrongAnswers = new();
            public string ExpectedEnding;
            /// <summary>Nodo final concreto, para comprobar las variantes (matices) de un mismo final.</summary>
            public string ExpectedNode;
            public Dictionary<string, float> ExpectedVars = new();
            public string SaveAndResumeAt;
            public (string node, string choice)? MustBeHidden;
        }

        public static IEnumerable<Route> Routes()
        {
            var elena = new Dictionary<string, string[]>
            {
                ["E1-01"] = new[] { "esperar" }, ["E1-02"] = new[] { "intacto" }, ["E1-03"] = new[] { "conversar" },
                ["E1-04"] = new[] { "verdad" }, ["E1-05"] = new[] { "parar" }, ["E1-06"] = new[] { "mensaje" },
                ["E1-07"] = new[] { "responder" }, ["E1-09"] = new[] { "borrar" }
            };
            var maraton = new Dictionary<string, string[]>
            {
                ["E1-01"] = new[] { "abrir" }, ["E1-02"] = new[] { "ajustar" }, ["E1-03"] = new[] { "costumbre" },
                ["E1-04"] = new[] { "fingir" }, ["E1-05"] = new[] { "seguir" }, ["E1-06"] = new[] { "extra", "extra", "extra", "dormir" },
                ["E1-07"] = new[] { "visto" }, ["E1-09"] = new[] { "conservar" }
            };

            yield return new Route
            {
                Name = "E1 agridulce: ruta de Elena (doc 03 tabla 6), con guardado y reanudación",
                Episode = "e1", Choices = elena, ExpectedEnding = "e1_agridulce",
                ExpectedVars = { ["confianza_elena"] = 6, ["recuerdos_perdidos"] = 5 },
                SaveAndResumeAt = "E1-06"
            };
            yield return new Route
            {
                Name = "E1 negro: maratón de tres sesiones",
                Episode = "e1", Choices = maraton, ExpectedEnding = "e1_negro",
                ExpectedVars = { ["nostalgia"] = 10, ["recuerdos_perdidos"] = 12, ["confianza_elena"] = 0 }
            };
            yield return new Route
            {
                Name = "E1 trampa por lectura errónea (R4): falla E1-08 y no ve «Borrar Ayer»",
                Episode = "e1",
                Choices = new Dictionary<string, string[]>(elena) { ["E1-09"] = new[] { "tarde" } },
                WrongAnswers = { "E1-08" }, ExpectedEnding = "e1_trampa",
                MustBeHidden = ("E1-09", "borrar")
            };
            yield return new Route
            {
                Name = "E1 trampa (b): borra con confianza < 6",
                Episode = "e1",
                Choices = new Dictionary<string, string[]>(elena) { ["E1-04"] = new[] { "fingir" } },
                ExpectedEnding = "e1_trampa", ExpectedVars = { ["confianza_elena"] = 4 }
            };
            yield return new Route
            {
                Name = "E1 trampa (c): umbral negro cumplido pero borra",
                Episode = "e1",
                Choices = new Dictionary<string, string[]>(maraton) { ["E1-09"] = new[] { "borrar" } },
                ExpectedEnding = "e1_trampa", ExpectedNode = "E1-11b"
            };

            // ── Episodio 2 (doc 03 §5) ──
            var lucia = new Dictionary<string, string[]>
            {
                ["E2-01"] = new[] { "instalar" }, ["E2-02"] = new[] { "corto" }, ["E2-03"] = new[] { "sostener" },
                ["E2-04"] = new[] { "cena" }, ["E2-05"] = new[] { "confrontar" }, ["E2-06"] = new[] { "plazo" },
                ["E2-07"] = new[] { "contarle" }, ["E2-08"] = new[] { "negarte" }, ["E2-09"] = new[] { "cafe" },
                ["E2-10d"] = new[] { "desinstalar" }
            };
            yield return new Route
            {
                Name = "E2 agridulce: tres escenas humanas y el café, con guardado y reanudación",
                Episode = "e2", Choices = lucia, ExpectedEnding = "e2_agridulce",
                ExpectedVars = { ["vinculo_real"] = 8, ["vinculo_sol"] = 2, ["soledad"] = 4 },
                SaveAndResumeAt = "E2-07"
            };
            yield return new Route
            {
                Name = "E2 negro: aislamiento total y aceptación anticipada en E2-06 (aceleración por soledad)",
                Episode = "e2",
                Choices = new Dictionary<string, string[]>
                {
                    ["E2-01"] = new[] { "instalar" }, ["E2-02"] = new[] { "contar" }, ["E2-03"] = new[] { "retirarte" },
                    ["E2-04"] = new[] { "excusa" }, ["E2-05"] = new[] { "ignorar" }, ["E2-06"] = new[] { "aceptar_ya" },
                    ["E2-07"] = new[] { "chatear" }, ["E2-08"] = new[] { "cuentas" }, ["E2-09"] = new[] { "cancelar" }
                },
                ExpectedEnding = "e2_negro", ExpectedVars = { ["vinculo_sol"] = 10, ["soledad"] = 10, ["vinculo_real"] = 0 }
            };
            yield return new Route
            {
                Name = "E2 trampa: degradar a «modo amistad»",
                Episode = "e2",
                Choices = new Dictionary<string, string[]>(lucia) { ["E2-10d"] = new[] { "amistad" } },
                ExpectedEnding = "e2_trampa", ExpectedNode = "E2-12"
            };
            yield return new Route
            {
                Name = "E2 trampa por lectura errónea (R4): falla E2-09, llega tarde al café y recae al desinstalar",
                Episode = "e2",
                Choices = new Dictionary<string, string[]>(lucia) { ["E2-09"] = new[] { "tarde" } },
                WrongAnswers = { "E2-09" }, MustBeHidden = ("E2-09", "cafe"),
                ExpectedEnding = "e2_trampa", ExpectedNode = "E2-12b", ExpectedVars = { ["vinculo_real"] = 4 }
            };
            yield return new Route
            {
                Name = "E2 instalación forzada: tres cierres del anuncio",
                Episode = "e2",
                Choices = new Dictionary<string, string[]>(lucia) { ["E2-01"] = new[] { "cerrar", "cerrar", "cerrar_otra" } },
                ExpectedEnding = "e2_agridulce", ExpectedVars = { ["cierres"] = 3, ["vinculo_sol"] = 2 }
            };

            // ── Episodio 3 (doc 03 §6, tabla 15) ──
            var apartamento = new Dictionary<string, string[]>
            {
                ["E3-01"] = new[] { "aplicar" }, ["E3-02"] = new[] { "escuchar" }, ["E3-03"] = new[] { "sugerida" },
                ["E3-04"] = new[] { "rapida" }, ["E3-05"] = new[] { "esperar" }, ["E3-06"] = new[] { "callar" },
                ["E3-07"] = new[] { "basta" }, ["E3-08"] = new[] { "mentir" }, ["E3-09"] = new[] { "prestar" },
                ["E3-10m"] = new[] { "empujon" }
            };
            var limpia = new Dictionary<string, string[]>
            {
                ["E3-01"] = new[] { "aplicar" }, ["E3-02"] = new[] { "colgar" }, ["E3-03"] = new[] { "defender" },
                ["E3-04"] = new[] { "ceder" }, ["E3-05"] = new[] { "esperar" }, ["E3-06"] = new[] { "preguntar" },
                ["E3-07"] = new[] { "basta" }, ["E3-08"] = new[] { "contar" }, ["E3-09"] = new[] { "prestar" }
            };
            yield return new Route
            {
                Name = "E3 negro: entrega total (20 clics), firma automática y ajuste de red",
                Episode = "e3",
                Choices = new Dictionary<string, string[]>(limpia) { ["E3-07"] = new[] { "cinco", "cinco", "cinco", "cinco", "basta" } },
                ExpectedEnding = "e3_negro", ExpectedVars = { ["aval_score"] = 4.9f, ["marta_score"] = 3.1f, ["conformidad"] = 10 },
                SaveAndResumeAt = "E3-08"
            };
            yield return new Route
            {
                Name = "E3 negro mixto: 15 clics más escuchar al asesor",
                Episode = "e3",
                Choices = new Dictionary<string, string[]>(limpia)
                    { ["E3-02"] = new[] { "escuchar" }, ["E3-07"] = new[] { "cinco", "cinco", "cinco", "basta" } },
                ExpectedEnding = "e3_negro", ExpectedVars = { ["conformidad"] = 8.5f, ["marta_score"] = 3.1f }
            };
            yield return new Route
            {
                Name = "E3 trampa plena sin víctima: préstamo y vía protegida",
                Episode = "e3", Choices = apartamento, ExpectedEnding = "e3_trampa", ExpectedNode = "E3-12",
                ExpectedVars = { ["aval_score"] = 4.9f, ["marta_score"] = 4.0f, ["conformidad"] = 5 }
            };
            yield return new Route
            {
                Name = "E3 trampa «a medias»: Marta entra en la librería",
                Episode = "e3",
                Choices = new Dictionary<string, string[]>(apartamento) { ["E3-05"] = new[] { "invitar" } },
                ExpectedEnding = "e3_trampa", ExpectedNode = "E3-12b", ExpectedVars = { ["marta_score"] = 3.6f }
            };
            yield return new Route
            {
                Name = "E3 lectura errónea (R4): falla E3-05, no ve «esperar afuera» y firma «a medias»",
                Episode = "e3",
                Choices = new Dictionary<string, string[]>(apartamento) { ["E3-05"] = new[] { "juntos" } },
                WrongAnswers = { "E3-05" }, MustBeHidden = ("E3-05", "esperar"),
                ExpectedEnding = "e3_trampa", ExpectedNode = "E3-12b", ExpectedVars = { ["marta_score"] = 3.6f }
            };
            yield return new Route
            {
                Name = "E3 agridulce limpio: denegación y baja con Gloria",
                Episode = "e3", Choices = limpia, ExpectedEnding = "e3_agridulce", ExpectedNode = "E3-11",
                ExpectedVars = { ["aval_score"] = 4.25f, ["marta_score"] = 4.0f, ["conformidad"] = 0 }
            };
            yield return new Route
            {
                Name = "E3 agridulce con deuda: declina el empujón en la banda media",
                Episode = "e3",
                Choices = new Dictionary<string, string[]>(apartamento) { ["E3-10m"] = new[] { "declinar" } },
                ExpectedEnding = "e3_agridulce", ExpectedNode = "E3-11", ExpectedVars = { ["aval_score"] = 4.3f }
            };
            yield return new Route
            {
                Name = "E3 agridulce amargo: excusa y bandera, Marta en cuarentena",
                Episode = "e3",
                Choices = new Dictionary<string, string[]>(limpia) { ["E3-05"] = new[] { "invitar" }, ["E3-09"] = new[] { "excusa" } },
                ExpectedEnding = "e3_agridulce", ExpectedNode = "E3-11b", ExpectedVars = { ["marta_score"] = 2.8f }
            };
        }

        [MenuItem("StoryBranch/Simular rutas de referencia")]
        public static void RunMenu()
        {
            bool ok = RunAllInternal(out string report);
            Debug.Log(report);
            EditorUtility.DisplayDialog("Simular rutas", ok ? "Todas las rutas llegan a su final." : "Hay rutas con fallos. Ver la consola.", "OK");
        }

        /// <summary>Uso en batch: -executeMethod StoryBranch.EditorTools.RouteSimulator.RunAll</summary>
        public static void RunAll()
        {
            bool ok = RunAllInternal(out string report);
            Debug.Log(report);
            EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool RunAllInternal(out string report)
        {
            var episodes = StoryValidator.LoadFolder(out _);
            var sb = new StringBuilder("[StoryBranch] Simulación de rutas\n");
            bool allOk = true;
            foreach (var route in Routes())
            {
                if (!episodes.Exists(e => e.id == route.Episode))
                {
                    sb.AppendLine($"– {route.Name}: episodio {route.Episode} no cargado, se omite");
                    continue;
                }
                try
                {
                    string result = Play(route, episodes);
                    sb.AppendLine(result == null ? $"✓ {route.Name}" : $"✗ {route.Name}: {result}");
                    allOk &= result == null;
                }
                catch (Exception ex)
                {
                    sb.AppendLine($"✗ {route.Name}: excepción {ex.Message}");
                    allOk = false;
                }
            }
            report = sb.ToString();
            return allOk;
        }

        /// <summary>Devuelve null si la ruta cumple lo esperado; si no, la descripción del fallo.</summary>
        public static string Play(Route route, List<EpisodeData> episodes) => Play(route, episodes, new MemoryStore());

        public static string Play(Route route, List<EpisodeData> episodes, ISaveStore store,
            Func<GameSession, bool> stop = null, Action<GameSession> observe = null)
        {
            var session = new GameSession(episodes, store);
            session.StartEpisode(route.Episode);
            var cursor = new Dictionary<string, int>();
            var answeredWrongOnce = new HashSet<string>();
            bool resumed = false;

            for (int step = 0; step < 500; step++)
            {
                var e = session.Engine;
                observe?.Invoke(session);
                if (stop?.Invoke(session) == true) return null;
                switch (e.State)
                {
                    case StoryStateId.Reading:
                    case StoryStateId.Feedback:
                        e.Continue();
                        break;

                    case StoryStateId.Question:
                    {
                        var q = e.CurrentQuestion;
                        bool wrong = route.WrongAnswers.Contains(q.id);
                        int option = wrong ? (q.correct + 1) % q.options.Count : q.correct;
                        if (wrong) answeredWrongOnce.Add(q.id);
                        e.Answer(option);
                        break;
                    }

                    case StoryStateId.Choice:
                    {
                        string nodeId = e.CurrentNode.id;
                        if (route.MustBeHidden.HasValue && route.MustBeHidden.Value.node == nodeId)
                        {
                            string hidden = route.MustBeHidden.Value.choice;
                            if (e.GetAvailableChoices().Exists(c => c.id == hidden))
                                return $"la opción «{hidden}» debía estar oculta en {nodeId}";
                        }

                        if (!resumed && nodeId == route.SaveAndResumeAt)
                        {
                            // Guardar, crear una sesión nueva desde el mismo almacén y reanudar (R15).
                            session = new GameSession(episodes, store);
                            if (!session.CanContinue) return "no hay partida guardada para reanudar";
                            session.ContinueSaved();
                            resumed = true;
                            break;
                        }

                        if (!route.Choices.TryGetValue(nodeId, out var plan)) return $"la ruta no define qué elegir en {nodeId}";
                        int i = cursor.TryGetValue(nodeId, out var k) ? k : 0;
                        if (i >= plan.Length) return $"la ruta se quedó sin opciones en {nodeId}";
                        cursor[nodeId] = i + 1;
                        var choice = e.GetAvailableChoices().Find(c => c.id == plan[i]);
                        if (choice == null) return $"opción «{plan[i]}» no disponible en {nodeId}";
                        e.Choose(choice);
                        break;
                    }

                    case StoryStateId.Ending:
                    {
                        string got = e.CurrentNode.endingId;
                        if (got != route.ExpectedEnding) return $"final {got}, se esperaba {route.ExpectedEnding} (vars: {Dump(e.Vars)})";
                        if (route.ExpectedNode != null && e.CurrentNode.id != route.ExpectedNode)
                            return $"nodo final {e.CurrentNode.id}, se esperaba la variante {route.ExpectedNode}";
                        foreach (var kv in route.ExpectedVars)
                            if (Math.Abs(e.Vars.Get(kv.Key) - kv.Value) > 0.001f)
                                return $"{kv.Key} = {e.Vars.Get(kv.Key)}, se esperaba {kv.Value}";
                        if (route.SaveAndResumeAt != null && !resumed) return "no se probó la reanudación";
                        if (!session.Endings.Unlocked.Contains(got)) return "la galería no registró el final (Observer)";
                        if (session.Data.hasCurrent) return "la partida terminada sigue marcada como en curso";
                        return null;
                    }

                    default:
                        return $"estado inesperado {e.State} en {e.CurrentNode?.id}";
                }
            }
            return "demasiados pasos: posible bucle";
        }

        static string Dump(VariableStore vars) =>
            string.Join(", ", vars.Snapshot().Select(v => $"{v.name}={v.value}"));
    }
}
