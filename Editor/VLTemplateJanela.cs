// VirtuALLme Template VIROO — janela (VirtuALLme > Template VIROO): instalar/atualizar e, para o administrador, publicar versões.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace VirtuALLme.TemplateViroo
{
    public class VLTemplateJanela : EditorWindow
    {
        const string VersaoUnity = "6000.3.12f1";
        const string Marcador = "ProjectSettings/VirtuALLmeTemplate.json";

        [Serializable] class Instalado { public string versao; public string data; public bool abrir; }
        const string CenaInicio = "Assets/VirtuALLme/SCENES/Inicio VirtuALLme.unity";

        /// <summary>Depois da instalação (e do reinício), abre a cena de início do template.</summary>
        [InitializeOnLoadMethod]
        static void AbrirCenaInicial()
        {
            EditorApplication.delayCall += () =>
            {
                var inst = LerInstalado();
                if (inst == null || !inst.abrir || EditorApplication.isPlayingOrWillChangePlaymode) return;
                inst.abrir = false;
                File.WriteAllText(Path.Combine(Raiz, Marcador), JsonUtility.ToJson(inst, true));
                if (File.Exists(Path.Combine(Raiz, CenaInicio)))
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(CenaInicio);
            };
        }

        string tokenColado = "", estado = "", versaoNova = "1.0.4", notas = "", senha = "", tokenLeitura = "", senhaNova = "", senhaNova2 = "";
        float progresso = -1;
        bool ocupado, admin, avancado;
        VLTemplateGitHub.Release ultima;
        Vector2 scroll;

        static readonly Color Azul = new Color(0.12f, 0.55f, 0.95f);

        [MenuItem("VirtuALLme/Template VIROO/Instalar ou atualizar", false, 0)]
        public static void Abrir() { var j = GetWindow<VLTemplateJanela>("Template VIROO"); j.minSize = new Vector2(420, 460); }

        [MenuItem("VirtuALLme/Template VIROO/Ajuda (passo a passo)", false, 20)]
        static void Ajuda() => EditorUtility.DisplayDialog("Template VIROO — passo a passo",
            "1. Unity Hub ▸ New project ▸ Universal 3D, versão " + VersaoUnity + ", nome próprio da demo.\n" +
            "2. Instalar este pacote: Package Manager ▸ + ▸ Install package from git URL ▸ " + VLTemplateGitHub.UrlGit + "\n   (ou copiar a pasta com.virtuallme.template-viroo para Packages).\n" +
            "3. VirtuALLme ▸ Template VIROO ▸ Instalar ou atualizar.\n" +
            "4. Colar o token GitHub (só a primeira vez neste PC) ▸ Guardar.\n" +
            "5. Ver versão disponível ▸ Instalar no projeto atual. O Unity reinicia sozinho.\n" +
            "6. Criar o repositório próprio da demo no Unity Version Control (nunca usar o do template).", "OK");

        void OnEnable() => EditorApplication.update += Atualizar;
        void OnDisable() => EditorApplication.update -= Atualizar;
        void Atualizar() { if (ocupado) Repaint(); }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            var titulo = new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };
            titulo.normal.textColor = Azul;
            GUILayout.Label("VirtuALLme — Template VIROO", titulo);
            EditorGUILayout.LabelField("Repositório", VLTemplateGitHub.Dono + "/" + VLTemplateGitHub.Repositorio);
            var inst = LerInstalado();
            EditorGUILayout.LabelField("Neste projeto", inst != null ? "versão " + inst.versao + " (" + inst.data + ")" : "ainda não instalado");
            if (Application.unityVersion != VersaoUnity)
                EditorGUILayout.HelpBox("Este Unity é " + Application.unityVersion + ". O template foi feito para " + VersaoUnity + ".", MessageType.Warning);

            EditorGUILayout.Space(6);
            GUILayout.Label("1. Acesso ao GitHub (só neste PC)", EditorStyles.boldLabel);
            string token = VLTemplateGitHub.LerToken();
            using (new EditorGUI.DisabledScope(ocupado))
            {
                if (!string.IsNullOrEmpty(token))
                {
                    EditorGUILayout.HelpBox("Token guardado em %USERPROFILE%\\.virtuallme\\template-viroo.json (fora do projeto).", MessageType.Info);
                    if (GUILayout.Button("Esquecer token")) VLTemplateGitHub.ApagarToken();
                }
                else
                {
                    var acesso = LerAcesso();
                    if (acesso != null)
                    {
                        EditorGUILayout.HelpBox("Escreva a senha da equipa VirtuALLme (pedir ao administrador). Só é pedida uma vez neste PC.", MessageType.None);
                        senha = EditorGUILayout.PasswordField("Senha da equipa", senha);
                        if (GUILayout.Button("Entrar") && senha.Length > 0)
                        {
                            string t = VLTemplateGitHub.Decifrar(acesso, senha);
                            senha = ""; GUI.FocusControl(null);
                            if (t == null) estado = "Senha errada.";
                            else { VLTemplateGitHub.GuardarToken(t); estado = "Acesso guardado neste PC."; }
                        }
                    }
                    avancado = EditorGUILayout.Foldout(avancado || acesso == null, "Usar token GitHub (avançado)", true);
                    if (avancado)
                    {
                    if (GUILayout.Button("Abrir a página de tokens")) Application.OpenURL("https://github.com/settings/personal-access-tokens/new");
                    tokenColado = EditorGUILayout.PasswordField("Token", tokenColado);
                    if (GUILayout.Button("Guardar") && tokenColado.Trim().Length > 10) { VLTemplateGitHub.GuardarToken(tokenColado.Trim()); tokenColado = ""; GUI.FocusControl(null); }
                    }
                }

                EditorGUILayout.Space(6);
                GUILayout.Label("2. Instalar ou atualizar", EditorStyles.boldLabel);
                using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(token)))
                {
                    if (GUILayout.Button("Ver versão disponível")) Correr(async () => { Estado("A consultar o GitHub…"); ultima = await VLTemplateGitHub.UltimaVersao(token); Estado("Disponível: " + ultima.tag_name); });
                    if (ultima != null)
                    {
                        var a = Anexo(ultima);
                        EditorGUILayout.LabelField("Versão", ultima.tag_name + (a != null ? "  (" + (a.size / 1048576f).ToString("0") + " MB)" : "  — sem ficheiro .zip"));
                        if (!string.IsNullOrEmpty(ultima.body)) EditorGUILayout.HelpBox(ultima.body, MessageType.None);
                        using (new EditorGUI.DisabledScope(a == null))
                        {
                            var b = GUI.backgroundColor; GUI.backgroundColor = Azul;
                            if (GUILayout.Button("Instalar no projeto atual", GUILayout.Height(32))) Instalar(token, ultima, a);
                            GUI.backgroundColor = b;
                        }
                    }
                }

                EditorGUILayout.Space(10);
                // Só no projeto de origem do template: a equipa nunca vê esta parte.
                if (ProjetoOrigem) admin = EditorGUILayout.Foldout(admin, "Publicar nova versão (administrador)", true);
                if (ProjetoOrigem && admin)
                {
                    EditorGUILayout.HelpBox("Usar só no projeto de origem do template (VIROO Model Demo). Cria um .zip com Assets, Packages e ProjectSettings deste projeto e publica-o como Release no GitHub. O token precisa de Contents: Read and write (e Administration: Read and write na primeira vez, para criar o repositório).", MessageType.None);
                    versaoNova = EditorGUILayout.TextField("Versão", versaoNova);
                    EditorGUILayout.LabelField("Notas da versão");
                    notas = EditorGUILayout.TextArea(notas, GUILayout.MinHeight(50));
                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(token) || string.IsNullOrWhiteSpace(versaoNova)))
                        if (GUILayout.Button("Criar .zip e publicar")) Publicar(token, versaoNova.Trim().TrimStart('v'), notas, true);
                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(token)))
                        if (GUILayout.Button("Enviar só o instalador (sem nova versão do template)")) Publicar(token, null, null, false);

                    EditorGUILayout.Space(6);
                    GUILayout.Label("Senha da equipa", EditorStyles.boldLabel);
                    EditorGUILayout.HelpBox("Cifra o token de LEITURA da equipa com uma senha (AES-256). Vai cifrado no instalador público; só quem sabe a senha entra. Use 12+ caracteres. Depois carregue em «Enviar só o instalador».", MessageType.None);
                    EditorGUILayout.LabelField("Estado", LerAcesso() != null ? "senha definida" : "sem senha definida");
                    tokenLeitura = EditorGUILayout.PasswordField("Token de leitura", tokenLeitura);
                    senhaNova = EditorGUILayout.PasswordField("Nova senha", senhaNova);
                    senhaNova2 = EditorGUILayout.PasswordField("Repetir senha", senhaNova2);
                    if (GUILayout.Button("Definir senha da equipa"))
                    {
                        if (tokenLeitura.Trim().Length < 20) estado = "Cole o token de leitura.";
                        else if (senhaNova.Length < 12) estado = "A senha deve ter pelo menos 12 caracteres.";
                        else if (senhaNova != senhaNova2) estado = "As senhas não coincidem.";
                        else
                        {
                            GuardarAcesso(VLTemplateGitHub.Cifrar(tokenLeitura.Trim(), senhaNova));
                            tokenLeitura = senhaNova = senhaNova2 = ""; GUI.FocusControl(null);
                            estado = "Senha definida. Carregue em «Enviar só o instalador» para a equipa a receber.";
                        }
                    }
                }
            }

            EditorGUILayout.Space(8);
            if (progresso >= 0) EditorGUI.ProgressBar(GUILayoutUtility.GetRect(18, 18), progresso, (progresso * 100).ToString("0") + "%");
            if (!string.IsNullOrEmpty(estado)) EditorGUILayout.HelpBox(estado, MessageType.None);
            EditorGUILayout.EndScrollView();
        }

        static VLTemplateGitHub.Asset Anexo(VLTemplateGitHub.Release r) => r.assets?.FirstOrDefault(x => x.name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));

        void Estado(string s) { estado = s; Debug.Log("[VirtuALLme Template] " + s); }

        async void Correr(Func<Task> f)
        {
            if (ocupado) return;
            ocupado = true;
            try { await f(); }
            catch (Exception e) { estado = "Erro: " + e.Message; Debug.LogWarning("[VirtuALLme Template] " + e); }
            finally { ocupado = false; progresso = -1; Repaint(); }
        }

        static string Raiz => Directory.GetParent(Application.dataPath).FullName;
        const string NomeProjetoOrigem = "VIROO Model Demo";
        static bool ProjetoOrigem => string.Equals(Path.GetFileName(Raiz), NomeProjetoOrigem, StringComparison.OrdinalIgnoreCase);

        static string PastaPacote => UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(VLTemplateJanela).Assembly)?.resolvedPath;
        static string FicheiroAcesso => PastaPacote == null ? null : Path.Combine(PastaPacote, "Equipa~", "acesso.json");

        static VLTemplateGitHub.Acesso LerAcesso()
        {
            try { var f = FicheiroAcesso; return f != null && File.Exists(f) ? JsonUtility.FromJson<VLTemplateGitHub.Acesso>(File.ReadAllText(f)) : null; }
            catch { return null; }
        }

        static void GuardarAcesso(VLTemplateGitHub.Acesso a)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FicheiroAcesso));
            File.WriteAllText(FicheiroAcesso, JsonUtility.ToJson(a, true));
        }

        static Instalado LerInstalado()
        {
            try { var f = Path.Combine(Raiz, Marcador); return File.Exists(f) ? JsonUtility.FromJson<Instalado>(File.ReadAllText(f)) : null; }
            catch { return null; }
        }

        // ================= INSTALAR =================
        void Instalar(string token, VLTemplateGitHub.Release r, VLTemplateGitHub.Asset a)
        {
            if (!EditorUtility.DisplayDialog("Instalar Template VIROO " + r.tag_name,
                "O conteúdo do template vai ser copiado para este projeto:\n\n• Assets (pastas VirtuALLme, cenas, etc.) — ficheiros com o mesmo nome são substituídos\n• Packages (manifest + pacotes VirtuALLme)\n• ProjectSettings\n\nAntes disso é feita uma cópia de segurança em VirtuALLme_Backup. No fim o Unity reinicia.\n\nGuarde a cena aberta antes de continuar.", "Instalar", "Cancelar"))
                return;
            if (!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Correr(async () =>
            {
                string temp = Path.Combine(Raiz, "Temp", "VLTemplate");
                string zip = Path.Combine(temp, a.name);
                Estado("A descarregar " + a.name + "…");
                progresso = 0;
                await VLTemplateGitHub.Descarregar(token, a, zip, p => progresso = p);

                Estado("A preparar a instalação…");
                AssetDatabase.DisallowAutoRefresh();
                try
                {
                    string manifestoAtual = File.ReadAllText(Path.Combine(Raiz, "Packages", "manifest.json"));
                    await Task.Run(() => Aplicar(zip, manifestoAtual, r.tag_name.TrimStart('v'), p => progresso = p, s => estado = s));
                }
                catch { AssetDatabase.AllowAutoRefresh(); throw; }

                Estado("Instalado. A reiniciar o Unity…");
                EditorUtility.DisplayDialog("Template VIROO", "Instalação concluída (" + r.tag_name + ").\nO Unity vai reiniciar para importar tudo. A primeira abertura pode demorar alguns minutos.", "Reiniciar");
                EditorApplication.OpenProject(Raiz);
            });
        }

        static void Aplicar(string zip, string manifestoAtual, string versao, Action<float> progresso, Action<string> estado)
        {
            string raiz = RaizThread;
            // 1. Cópia de segurança
            string bak = Path.Combine(raiz, "VirtuALLme_Backup", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"));
            Directory.CreateDirectory(bak);
            File.WriteAllText(Path.Combine(bak, "manifest.json"), manifestoAtual);
            CopiarPasta(Path.Combine(raiz, "ProjectSettings"), Path.Combine(bak, "ProjectSettings"));

            // 2. Extrair por cima do projeto
            estado("A copiar ficheiros do template…");
            string manifestoTemplate = null;
            using (var z = ZipFile.OpenRead(zip))
            {
                var entradas = z.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
                for (int i = 0; i < entradas.Count; i++)
                {
                    var e = entradas[i];
                    string rel = e.FullName.Replace('\\', '/');
                    if (rel.Contains("..")) continue;
                    if (!(rel.StartsWith("Assets/") || rel.StartsWith("Packages/") || rel.StartsWith("ProjectSettings/"))) continue;
                    if (rel.StartsWith("Packages/" + VLTemplateGitHub.NomePacote + "/")) continue;
                    if (rel == "ProjectSettings/ProjectVersion.txt" || rel == "Packages/packages-lock.json") continue;
                    if (rel == "Packages/manifest.json") { using (var s = new StreamReader(e.Open())) manifestoTemplate = s.ReadToEnd(); continue; }
                    string destino = Path.Combine(raiz, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(destino));
                    e.ExtractToFile(destino, true);
                    if (i % 50 == 0) progresso((float)i / entradas.Count);
                }
            }

            // 3. manifest: o do template + manter este instalador se veio por URL Git
            if (manifestoTemplate != null)
            {
                var m = Regex.Match(manifestoAtual, "\"" + Regex.Escape(VLTemplateGitHub.NomePacote) + "\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success && !manifestoTemplate.Contains(VLTemplateGitHub.NomePacote))
                    manifestoTemplate = Regex.Replace(manifestoTemplate, "\"dependencies\"\\s*:\\s*\\{", "\"dependencies\": {\n    \"" + VLTemplateGitHub.NomePacote + "\": \"" + m.Groups[1].Value + "\",", RegexOptions.None, TimeSpan.FromSeconds(2));
                File.WriteAllText(Path.Combine(raiz, "Packages", "manifest.json"), manifestoTemplate);
                try { File.Delete(Path.Combine(raiz, "Packages", "packages-lock.json")); } catch { }
            }

            File.WriteAllText(Path.Combine(raiz, Marcador), JsonUtility.ToJson(new Instalado { versao = versao, data = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), abrir = true }, true));
            progresso(1);
        }

        static string raizCache;
        static string RaizThread => raizCache;
        [InitializeOnLoadMethod] static void GuardarRaiz() => raizCache = Directory.GetParent(Application.dataPath).FullName;

        static void CopiarPasta(string origem, string destino)
        {
            if (!Directory.Exists(origem)) return;
            foreach (var f in Directory.GetFiles(origem, "*", SearchOption.AllDirectories))
            {
                string d = Path.Combine(destino, f.Substring(origem.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(d));
                File.Copy(f, d, true);
            }
        }

        // ================= PUBLICAR (administrador) =================
        void Publicar(string token, string versao, string notasVersao, bool comTemplate)
        {
            string txt = comTemplate
                ? "Vai ser criado um .zip com Assets, Packages e ProjectSettings DESTE projeto (" + Path.GetFileName(Raiz) + ") e publicado como Release PRIVADO em " + VLTemplateGitHub.Dono + "/" + VLTemplateGitHub.Repositorio + ".\n\nO código do instalador (sem conteúdo; a senha vai cifrada) é enviado para o repositório PÚBLICO " + VLTemplateGitHub.RepoInstalador + ".\n\nContinuar?"
                : "Vai ser enviado o código do instalador (sem conteúdo; a senha vai cifrada) para o repositório PÚBLICO " + VLTemplateGitHub.Dono + "/" + VLTemplateGitHub.RepoInstalador + ".\n\nContinuar?";
            if (!EditorUtility.DisplayDialog(comTemplate ? "Publicar Template VIROO v" + versao : "Enviar instalador", txt, "Continuar", "Cancelar"))
                return;
            AssetDatabase.SaveAssets();
            string pastaPacote = PastaPacote;

            Correr(async () =>
            {
                Estado("A preparar o repositório público do instalador…");
                await VLTemplateGitHub.GarantirRepositorio(token, VLTemplateGitHub.RepoInstalador, false);
                if (!string.IsNullOrEmpty(pastaPacote) && Directory.Exists(pastaPacote))
                {
                    Estado("A enviar o código do instalador…");
                    foreach (var f in Directory.GetFiles(pastaPacote, "*", SearchOption.AllDirectories))
                    {
                        string rel = f.Substring(pastaPacote.Length + 1).Replace('\\', '/');
                        if (rel.StartsWith(".") || rel.Contains("/.")) continue;
                        await VLTemplateGitHub.EnviarFicheiro(token, VLTemplateGitHub.RepoInstalador, rel, File.ReadAllBytes(f), "Instalador");
                    }
                }
                if (!comTemplate) { Estado("Instalador enviado. URL Git: " + VLTemplateGitHub.UrlGit); return; }

                string zip = Path.Combine(Raiz, "Temp", "VLTemplate", "VirtuALLme-Template-VIROO-" + versao + ".zip");
                Estado("A criar o .zip (pode demorar)…");
                progresso = 0;
                await Task.Run(() => CriarZip(zip, p => progresso = p));
                progresso = -1;
                await VLTemplateGitHub.GarantirRepositorio(token, VLTemplateGitHub.Repositorio, true);

                Estado("A criar o Release v" + versao + "…");
                var rel2 = await VLTemplateGitHub.CriarRelease(token, "v" + versao, "Template VIROO " + versao, string.IsNullOrWhiteSpace(notasVersao) ? "Template VIROO " + versao : notasVersao);
                Estado("A enviar o .zip (" + (new FileInfo(zip).Length / 1048576f).ToString("0") + " MB)…");
                progresso = 0;
                await VLTemplateGitHub.EnviarAnexo(token, rel2.id, zip, p => progresso = p);
                try { File.Delete(zip); } catch { }
                Estado("Publicado: v" + versao + ". A equipa já pode instalar.");
            });
        }

        static void CriarZip(string zip, Action<float> progresso)
        {
            string raiz = RaizThread;
            var ficheiros = new System.Collections.Generic.List<string>();
            foreach (var pasta in new[] { "Assets", "ProjectSettings" })
                ficheiros.AddRange(Directory.GetFiles(Path.Combine(raiz, pasta), "*", SearchOption.AllDirectories));
            ficheiros.Add(Path.Combine(raiz, "Packages", "manifest.json"));
            foreach (var d in Directory.GetDirectories(Path.Combine(raiz, "Packages")))
                if (!Path.GetFileName(d).Equals(VLTemplateGitHub.NomePacote, StringComparison.OrdinalIgnoreCase))
                    ficheiros.AddRange(Directory.GetFiles(d, "*", SearchOption.AllDirectories));

            Directory.CreateDirectory(Path.GetDirectoryName(zip));
            if (File.Exists(zip)) File.Delete(zip);
            using (var fs = File.Create(zip))
            using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                for (int i = 0; i < ficheiros.Count; i++)
                {
                    string rel = ficheiros[i].Substring(raiz.Length + 1).Replace('\\', '/');
                    if (rel == "ProjectSettings/ProjectVersion.txt" || rel.Contains("/.plastic") || rel.EndsWith(".DS_Store")) continue;
                    if (rel == "Packages/manifest.json")
                    {
                        // tira o próprio instalador do manifest publicado
                        string t = Regex.Replace(File.ReadAllText(ficheiros[i]), "\\s*\"" + Regex.Escape(VLTemplateGitHub.NomePacote) + "\"\\s*:\\s*\"[^\"]*\",?", "");
                        var en = z.CreateEntry(rel, System.IO.Compression.CompressionLevel.Optimal);
                        using (var w = new StreamWriter(en.Open(), new UTF8Encoding(false))) w.Write(t);
                        continue;
                    }
                    var e = z.CreateEntry(rel, System.IO.Compression.CompressionLevel.Optimal);
                    using (var s = e.Open()) using (var f = File.OpenRead(ficheiros[i])) f.CopyTo(s);
                    if (i % 50 == 0) progresso((float)i / ficheiros.Count);
                }
            }
        }
    }
}
