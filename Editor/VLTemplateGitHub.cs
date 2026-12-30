// VirtuALLme Template VIROO — ligação ao GitHub (releases privados) sem Git instalado.
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

namespace VirtuALLme.TemplateViroo
{
    public static class VLTemplateGitHub
    {
        public const string Dono = "projectvirtuallme";
        /// <summary>Repositório PRIVADO com o conteúdo do template (Releases).</summary>
        public const string Repositorio = "virtuallme.template-viroo";
        /// <summary>Repositório PÚBLICO só com o código deste instalador (para a URL Git funcionar sem conta GitHub).</summary>
        public const string RepoInstalador = "virtuallme.template-viroo-instalador";
        public const string UrlGit = "https://github.com/" + Dono + "/" + RepoInstalador + ".git";
        public const string NomePacote = "com.virtuallme.template-viroo";

        // ---------- Token: só neste PC, fora do projeto (nunca vai para o Version Control nem para o GitHub) ----------
        [Serializable] class Conta { public string token; }

        static string FicheiroConta => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".virtuallme", "template-viroo.json");

        public static string LerToken()
        {
            try { return File.Exists(FicheiroConta) ? JsonUtility.FromJson<Conta>(File.ReadAllText(FicheiroConta))?.token : null; }
            catch { return null; }
        }

        public static void GuardarToken(string token)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FicheiroConta));
            File.WriteAllText(FicheiroConta, JsonUtility.ToJson(new Conta { token = token }));
        }

        public static void ApagarToken() { try { File.Delete(FicheiroConta); } catch { } }

        // ---------- Modelos JSON ----------
        [Serializable] public class Asset { public long id; public string name; public long size; }
        [Serializable] public class Release { public long id; public string tag_name; public string name; public string body; public string published_at; public Asset[] assets; }
        [Serializable] public class Utilizador { public string login; }
        [Serializable] class Conteudo { public string sha; }
        [Serializable] class PedidoConteudo { public string message; public string content; public string sha; }
        [Serializable] class PedidoRepo { public string name; public string description; public bool @private = true; public bool auto_init = true; }
        [Serializable] class PedidoRelease { public string tag_name; public string name; public string body; }

        static HttpClient Cliente(string token, bool redirecionar = true, string aceitar = "application/vnd.github+json")
        {
            var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = redirecionar }) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("VirtuALLme-TemplateViroo-Unity/1.0");
            h.DefaultRequestHeaders.Accept.ParseAdd(aceitar);
            if (!string.IsNullOrEmpty(token)) h.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return h;
        }

        public class ErroGitHub : Exception { public readonly int Codigo; public ErroGitHub(int c, string m) : base(m) { Codigo = c; } }

        static string Explicar(int codigo, string corpo)
        {
            switch (codigo)
            {
                case 401: return "Token inválido ou expirado. Crie um token novo e guarde-o outra vez.";
                case 403: return "O token não tem permissão para isto (ou o limite de pedidos do GitHub foi atingido).";
                case 404: return "Não encontrado (ou sem acesso). Confirme a senha da equipa / o token.";
                default: return "GitHub respondeu " + codigo + ": " + (corpo ?? "").Substring(0, Math.Min(300, (corpo ?? "").Length));
            }
        }

        public static async Task<string> Pedido(string metodo, string caminho, string token, string json = null)
        {
            using (var h = Cliente(token))
            {
                var msg = new HttpRequestMessage(new HttpMethod(metodo), caminho.StartsWith("http") ? caminho : "https://api.github.com" + caminho);
                if (json != null) msg.Content = new StringContent(json, Encoding.UTF8, "application/json");
                var r = await h.SendAsync(msg);
                string corpo = await r.Content.ReadAsStringAsync();
                if (!r.IsSuccessStatusCode) throw new ErroGitHub((int)r.StatusCode, Explicar((int)r.StatusCode, corpo));
                return corpo;
            }
        }

        public static async Task<Utilizador> QuemSou(string token) => JsonUtility.FromJson<Utilizador>(await Pedido("GET", "/user", token));

        public static async Task<Release> UltimaVersao(string token) =>
            JsonUtility.FromJson<Release>(await Pedido("GET", $"/repos/{Dono}/{Repositorio}/releases/latest", token));

        /// <summary>Descarrega um anexo do release. O GitHub redireciona para um endereço assinado; o token não segue o redirecionamento.</summary>
        public static async Task Descarregar(string token, Asset a, string destino, Action<float> progresso)
        {
            string url;
            using (var h = Cliente(token, false, "application/octet-stream"))
            {
                var msg = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Dono}/{Repositorio}/releases/assets/{a.id}");
                var r = await h.SendAsync(msg, HttpCompletionOption.ResponseHeadersRead);
                if ((int)r.StatusCode >= 300 && (int)r.StatusCode < 400 && r.Headers.Location != null) url = r.Headers.Location.ToString();
                else if (r.IsSuccessStatusCode) { await Gravar(r, destino, a.size, progresso); Validar(destino); return; }
                else throw new ErroGitHub((int)r.StatusCode, Explicar((int)r.StatusCode, await r.Content.ReadAsStringAsync()));
            }
            using (var h = new HttpClient { Timeout = System.Threading.Timeout.InfiniteTimeSpan })
            {
                var r = await h.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                if (!r.IsSuccessStatusCode) throw new ErroGitHub((int)r.StatusCode, "Falha no download (" + (int)r.StatusCode + ").");
                await Gravar(r, destino, a.size, progresso);
            }
            Validar(destino);
        }

        static void Validar(string ficheiro)
        {
            var b = new byte[2];
            using (var f = File.OpenRead(ficheiro)) f.Read(b, 0, 2);
            if (b[0] != (byte)'P' || b[1] != (byte)'K')
                throw new Exception("O GitHub não devolveu o ficheiro .zip (resposta inesperada). Tente outra vez; se repetir, avise o administrador.");
        }

        static async Task Gravar(HttpResponseMessage r, string destino, long total, Action<float> progresso)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino));
            using (var s = await r.Content.ReadAsStreamAsync())
            using (var f = File.Create(destino))
            {
                var buf = new byte[1 << 20]; long lido = 0; int n;
                while ((n = await s.ReadAsync(buf, 0, buf.Length)) > 0)
                {
                    await f.WriteAsync(buf, 0, n); lido += n;
                    if (total > 0) progresso?.Invoke((float)((double)lido / total));
                }
            }
        }

        // ---------- Administração (publicar uma versão nova) ----------
        public static async Task GarantirRepositorio(string token, string repo, bool privado)
        {
            try { await Pedido("GET", $"/repos/{Dono}/{repo}", token); return; }
            catch (ErroGitHub e) when (e.Codigo == 404) { }
            var eu = await QuemSou(token);
            var corpo = JsonUtility.ToJson(new PedidoRepo { name = repo, @private = privado, description = "VirtuALLme - Template VIROO" });
            if (string.Equals(eu.login, Dono, StringComparison.OrdinalIgnoreCase)) await Pedido("POST", "/user/repos", token, corpo);
            else await Pedido("POST", $"/orgs/{Dono}/repos", token, corpo);
            await Task.Delay(2000);
        }

        public static async Task EnviarFicheiro(string token, string repo, string caminhoRepo, byte[] dados, string mensagem)
        {
            string url = $"/repos/{Dono}/{repo}/contents/{Uri.EscapeDataString(caminhoRepo).Replace("%2F", "/")}";
            string sha = null;
            try { sha = JsonUtility.FromJson<Conteudo>(await Pedido("GET", url, token)).sha; }
            catch (ErroGitHub e) when (e.Codigo == 404) { }
            var p = new PedidoConteudo { message = mensagem, content = Convert.ToBase64String(dados), sha = sha };
            string json = JsonUtility.ToJson(p);
            if (sha == null) json = json.Replace(",\"sha\":\"\"", "").Replace(",\"sha\":null", "");
            await Pedido("PUT", url, token, json);
        }

        public static async Task<Release> CriarRelease(string token, string tag, string nome, string notas) =>
            JsonUtility.FromJson<Release>(await Pedido("POST", $"/repos/{Dono}/{Repositorio}/releases", token,
                JsonUtility.ToJson(new PedidoRelease { tag_name = tag, name = nome, body = notas })));

        public static async Task EnviarAnexo(string token, long releaseId, string ficheiro, Action<float> progresso)
        {
            using (var h = Cliente(token))
            using (var f = File.OpenRead(ficheiro))
            {
                var conteudo = new ProgressoStream(f, progresso);
                var c = new StreamContent(conteudo, 1 << 20);
                c.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
                c.Headers.ContentLength = f.Length;
                var r = await h.PostAsync($"https://uploads.github.com/repos/{Dono}/{Repositorio}/releases/{releaseId}/assets?name={Uri.EscapeDataString(Path.GetFileName(ficheiro))}", c);
                if (!r.IsSuccessStatusCode) throw new ErroGitHub((int)r.StatusCode, Explicar((int)r.StatusCode, await r.Content.ReadAsStringAsync()));
            }
        }

        // ---------- Senha da equipa: o token de leitura vai CIFRADO no instalador público ----------
        [Serializable] public class Acesso { public string sal; public string iv; public string dados; public int iteracoes; }

        public static Acesso Cifrar(string tokenLeitura, string senha)
        {
            var sal = new byte[16]; var iv = new byte[16];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create()) { rng.GetBytes(sal); rng.GetBytes(iv); }
            const int it = 300000;
            using (var kdf = new System.Security.Cryptography.Rfc2898DeriveBytes(senha, sal, it, System.Security.Cryptography.HashAlgorithmName.SHA256))
            using (var aes = System.Security.Cryptography.Aes.Create())
            {
                aes.Key = kdf.GetBytes(32); aes.IV = iv;
                var claro = Encoding.UTF8.GetBytes("VLOK:" + tokenLeitura);
                using (var enc = aes.CreateEncryptor())
                    return new Acesso { sal = Convert.ToBase64String(sal), iv = Convert.ToBase64String(iv), iteracoes = it,
                        dados = Convert.ToBase64String(enc.TransformFinalBlock(claro, 0, claro.Length)) };
            }
        }

        /// <summary>Devolve o token se a senha estiver certa; null se estiver errada.</summary>
        public static string Decifrar(Acesso a, string senha)
        {
            try
            {
                using (var kdf = new System.Security.Cryptography.Rfc2898DeriveBytes(senha, Convert.FromBase64String(a.sal), a.iteracoes, System.Security.Cryptography.HashAlgorithmName.SHA256))
                using (var aes = System.Security.Cryptography.Aes.Create())
                {
                    aes.Key = kdf.GetBytes(32); aes.IV = Convert.FromBase64String(a.iv);
                    var c = Convert.FromBase64String(a.dados);
                    using (var dec = aes.CreateDecryptor())
                    {
                        string t = Encoding.UTF8.GetString(dec.TransformFinalBlock(c, 0, c.Length));
                        return t.StartsWith("VLOK:") ? t.Substring(5) : null;
                    }
                }
            }
            catch { return null; }
        }

        class ProgressoStream : Stream
        {
            readonly Stream s; readonly Action<float> p;
            public ProgressoStream(Stream s, Action<float> p) { this.s = s; this.p = p; }
            public override int Read(byte[] b, int o, int c) { int n = s.Read(b, o, c); p?.Invoke((float)((double)s.Position / s.Length)); return n; }
            public override bool CanRead => true; public override bool CanSeek => s.CanSeek; public override bool CanWrite => false;
            public override long Length => s.Length; public override long Position { get => s.Position; set => s.Position = value; }
            public override void Flush() { }
            public override long Seek(long o, SeekOrigin so) => s.Seek(o, so);
            public override void SetLength(long v) => throw new NotSupportedException();
            public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
        }
    }
}
