using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

namespace VKConversationStylesGenerator
{

    public sealed class OutputStyles
    {
        [JsonProperty("appearances")]
        public List<Appearance> Appearances { get; set; }

        [JsonProperty("backgrounds")]
        public List<Background> Backgrounds { get; set; }

        [JsonProperty("styles")]
        public List<Style> Styles { get; init; }

        [JsonProperty("creation_timestamp")]
        public long CreationTimestamp { get; set; }

        [JsonProperty("names")]
        public Dictionary<string, List<StyleLang>> Names { get; set; }
    }

    public static class Program
    {
        static string _outputPath = Environment.CurrentDirectory + Path.DirectorySeparatorChar;
        static string _accessToken;
        static bool _removeUnnecessaryBackgrounds = false;
        static bool _useLegoAppearance = false;
        static bool _onlyActual = false;
        static string _userAgent = string.Empty;
        static string _backgroundsURLPath = string.Empty;

        static OutputStyles _stylesInfo;
        static List<string> _failedBackgrounds = new List<string>();

        static void Main(string[] args)
        {
            var ver = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion.Split('+')[0];
            Console.WriteLine($"VK Conversation Styles Generator v{ver} by Elchin Orujov (ELOR)");
            foreach (string arg in args)
            {
                if (arg.StartsWith("-t="))
                {
                    _accessToken = arg.Substring(3);
                }
                else if (arg.StartsWith("-o="))
                {
                    string path = arg.Substring(3);
                    if (Path.IsPathFullyQualified(path)) _outputPath = path;
                }
                else if (arg == "-b")
                {
                    _removeUnnecessaryBackgrounds = true;
                }
                else if (arg == "-l")
                {
                    _useLegoAppearance = true;
                }
                else if (arg == "-a")
                {
                    _onlyActual = true;
                }
                else if (arg.StartsWith("-ua="))
                {
                    _userAgent = WebUtility.UrlDecode(arg.Substring(4));
                }
                else if (arg.StartsWith("-d="))
                {
                    string url = arg.Substring(3);
                    if (Uri.IsWellFormedUriString(url, UriKind.Absolute)) _backgroundsURLPath = url;
                    if (!_backgroundsURLPath.EndsWith("/")) _backgroundsURLPath = _backgroundsURLPath + "/";
                }
            }

#if DEBUG
            _accessToken = "YOUR_ACCESS_TOKEN_FOR_DEBUG_PURPOSES";
            _removeUnnecessaryBackgrounds = true;
            _useLegoAppearance = true;
            _onlyActual = true;
            _userAgent = "com.vk.vkclient/8200 (iPhone, iOS 15.0.1, iPhone10,4, Scale/2.0)";
            _backgroundsURLPath = "https://elorucov.github.io/laney/v2/backgrounds/";
#endif

            if (string.IsNullOrWhiteSpace(_accessToken)) WriteInstructionAndQuit();
            if (Path.EndsInDirectorySeparator(_outputPath)) _outputPath = Path.Combine(_outputPath, "chat_styles.json");
            Console.WriteLine($"Output file is {_outputPath}");
            Console.WriteLine($"Remove unnecessary backgrounds: {_removeUnnecessaryBackgrounds}");
            Console.WriteLine($"Pretend that the \"Lego\" design is enabled: {_useLegoAppearance}");
            Console.WriteLine($"Retrieve only actual styles: {_onlyActual}");
            if (!string.IsNullOrEmpty(_userAgent)) Console.WriteLine($"User-Agent: {_userAgent}");
            if (!string.IsNullOrEmpty(_backgroundsURLPath)) Console.WriteLine($"The backgrounds will be downloaded in output folder and their links in output file will be changed to \"{_backgroundsURLPath}file.png\"");
            Console.WriteLine(string.Empty);

            Start().Wait();
            SecondPhase().Wait();
            ProcessAndSave();

            if (_failedBackgrounds.Count > 0)
            {
                Console.WriteLine(string.Empty);
                Console.WriteLine("Below are links to backgrounds that failed loading:");
                foreach (string link in CollectionsMarshal.AsSpan(_failedBackgrounds))
                    Console.WriteLine(link);
            }

            Console.WriteLine("All done!");
        }

        private static async Task Start()
        {
            Console.Write($"Getting appearances, backgrounds and styles from VK... ");
            try
            {
                List<VKAPIMethod> methods = new List<VKAPIMethod> { 
                    new VKAPIMethod<GetAppearancesResponse>("messages.getAppearances", new Dictionary<string, string> {{ "show_hidden", "1" } }),
                    new VKAPIMethod<GetBackgroundsResponse>("messages.getBackgrounds", new Dictionary<string, string> {{ "show_hidden", "1" }}),
                    new VKAPIMethod<GetStylesResponse>("messages.getConversationStyles", new Dictionary<string, string> {{ "show_hidden", _onlyActual ? "0" : "1" } })
                };

                var responses = await CallBatchAsync(methods);

                foreach (var response in responses)
                {
                    if (response.Error != null) throw response.Error;
                }

                _stylesInfo = new OutputStyles
                {
                    Appearances = responses[0].GetResponse<GetAppearancesResponse>().Appearances,
                    Backgrounds = responses[1].GetResponse<GetBackgroundsResponse>().Backgrounds,
                    Styles = responses[2].GetResponse<GetStylesResponse>().Items
                };

                Console.WriteLine($"OK!");
                Console.WriteLine($"Appearances: {_stylesInfo.Appearances?.Count}, backgrounds: {_stylesInfo.Backgrounds?.Count}; styles: {_stylesInfo.Styles?.Count}.");
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAILED!");
                WriteErrorAndQuit(ex);
            }
        }

        private static async Task SecondPhase()
        {
            Console.Write($"Getting localized names from VK... ");
            try
            {
                List<VKAPIMethod> methods = new List<VKAPIMethod> {
                    new VKAPIMethod<GetStylesLangResponse>("messages.getConversationStylesLang", new Dictionary<string, string> { { "lang", "en" } }),
                    new VKAPIMethod<GetStylesLangResponse>("messages.getConversationStylesLang", new Dictionary<string, string> { { "lang", "ru" } }),
                    new VKAPIMethod<GetStylesLangResponse>("messages.getConversationStylesLang", new Dictionary<string, string> { { "lang", "uk" } })
                };

                var responses = await CallBatchAsync(methods);
                _stylesInfo.Names = new Dictionary<string, List<StyleLang>>();

                foreach (var response in responses)
                {
                    if (response.Error != null) throw response.Error;

                    var data = response.GetResponse<GetStylesLangResponse>();
                    _stylesInfo.Names.Add(data.Lang, data.Styles);
                }

                Console.WriteLine($"OK!");
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAILED!");
                WriteErrorAndQuit(ex);
            }
        }

        private static void ProcessAndSave()
        {
            try
            {
                // Removing unnecessary backgrounds
                if (_removeUnnecessaryBackgrounds)
                {
                    List<Background> necessary = new List<Background>();
                    foreach (Style style in CollectionsMarshal.AsSpan(_stylesInfo.Styles))
                    {
                        var background = _stylesInfo.Backgrounds.FirstOrDefault(b => b.Id == style.BackgroundId);
                        if (background != null) necessary.Add(background);
                    }
                    _stylesInfo.Backgrounds = necessary;
                }

                // Store only appearances that mentioned in styles if _onlyActual = true
                if (_onlyActual)
                {
                    List<Appearance> mentioned= new List<Appearance>();
                    foreach (Style style in CollectionsMarshal.AsSpan(_stylesInfo.Styles))
                    {
                        var appearance = _stylesInfo.Appearances.FirstOrDefault(b => b.Id == style.AppearanceId);
                        if (appearance != null) mentioned.Add(appearance);
                    }
                    _stylesInfo.Appearances = mentioned;
                }

                // Download backgrounds
                Console.WriteLine($"Starting download {_stylesInfo.Backgrounds.Count} background(s).");
                if (!string.IsNullOrEmpty(_backgroundsURLPath))
                {
                    for (ushort i = 0; i < _stylesInfo.Backgrounds.Count; i++)
                    {
                        var background = _stylesInfo.Backgrounds[i];
                        DownloadBackgroundAsync(background.Id + "_light", background.Light).Wait();
                        DownloadBackgroundAsync(background.Id + "_dark", background.Dark).Wait();
                        _stylesInfo.Backgrounds[i] = background;
                    }
                }

                Console.Write("Saving styles to file... ");
                _stylesInfo.CreationTimestamp = DateTimeOffset.Now.ToUnixTimeSeconds();

                string json = JsonConvert.SerializeObject(_stylesInfo, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
                File.WriteAllText(_outputPath, json);

                Console.WriteLine("OK!");
            }
            catch (Exception ex)
            {
                Console.WriteLine("FAILED!");
                WriteErrorAndQuit(ex);
            }
        }

        private static async Task DownloadBackgroundAsync(string name, BackgroundSources background)
        {
            Console.Write($"Downloading background \"{name}\". Type: {background.Type}... ");
            string link = string.Empty;

            if (background.Type == "vector" && background.Vector != null)
            {
                link = background.Vector.SVG?.Url;
            }
            else if (background.Type == "raster" && background.Raster != null)
            {
                link = background.Raster.Url;
            }
            if (string.IsNullOrEmpty(link))
            {
                Console.WriteLine("FAILED: Background object or links not found!");
                return;
            }

            var split = _outputPath.Split(Path.DirectorySeparatorChar).ToList();
            split.Remove(split.Last());
            string outputFolder = string.Join(Path.DirectorySeparatorChar, split);
            string outputFileName = $"{name}{Path.GetExtension(link)}";

            try
            {
                var data = await httpClient.GetByteArrayAsync(link);
                File.WriteAllBytes(Path.Combine(outputFolder, outputFileName), data);

                if (background.Type == "vector" && background.Vector != null)
                {
                    background.Vector.SVG.Url = $"{_backgroundsURLPath}{outputFileName}";
                }
                else if (background.Type == "raster" && background.Raster != null)
                {
                    background.Raster.Url = $"{_backgroundsURLPath}{outputFileName}";
                }

                Console.WriteLine($"OK! (file name: {outputFileName})");
            }
            catch (HttpRequestException hex)
            {
                _failedBackgrounds.Add(link);
                Console.WriteLine($"FAILED: {hex.Message}");
                return;
            }
        }

        private static void WriteInstructionAndQuit()
        {
            Console.WriteLine("Usage: vkcsg -t=ACCESS_TOKEN -o=OUTPUT -b -d=URL_FOLDER");
            Console.WriteLine("-t (required) — access token from official VK app (android, ios or vk messenger);");
            Console.WriteLine("-o (optional) — output path. If a file with the same name exist, it will be overwritten;");
            Console.WriteLine("-b (optional) — don't add unnecessary backgrounds whose IDs are not in styles;");
            Console.WriteLine("-d (optional) — download all backgrounds to output folder. Links of them in output file will be changed to local version of backgrounds (like this: \"url\":\"URL_FOLDER/mable_light.svg\").");
            Console.WriteLine("-l (optional) — pretend that the \"Lego\" design (the new VK design) is enabled;");
            Console.WriteLine("-a (optional) — retrieve only actual styles;");
            Console.WriteLine("-ua (optional) — user-agent (url-encoded!)");
            Console.WriteLine("");
            Console.WriteLine("Example: if you want to generate styles file without unnecessary backgrounds, download these backgrounds and then upload it all to your server, type this:");
            Console.WriteLine("vkcsg -t=TOKEN -o=D:\\Styles\\ -b -d=https://example.com/styles/");
            Process.GetCurrentProcess().Kill();
        }

        private static void WriteErrorAndQuit(Exception ex)
        {
            if (ex is APIException apiex)
            {
                Console.WriteLine($"VK API returns an error {apiex.Code}!\n{apiex.Message}");
            }
            else
            {
                Console.WriteLine($"An error occured! HResult: 0x{ex.HResult.ToString("x8")}!\n{ex.Message}");
            }
            Process.GetCurrentProcess().Kill();
        }

        #region API requests


        static HttpClient httpClient = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.All });

        //private static async Task<T> CallAPIAsync<T>(string jsonRequest)
        //{
        //    if (httpClient.DefaultRequestHeaders.Authorization == null)
        //        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

        //    HttpRequestMessage hmsg = new HttpRequestMessage(HttpMethod.Post, new Uri($"https://internal.api.r.vk.com/method/batch.call?v=5.291"));
        //    if (!string.IsNullOrEmpty(_userAgent)) hmsg.Headers.Add("User-Agent", _userAgent);
        //    if (_useLegoAppearance) hmsg.Headers.Add("X-LEGO-REDESIGN", "1");

        //    hmsg.Content = new StringContent(jsonRequest);

        //    var response = await httpClient.SendAsync(hmsg);
        //    response.EnsureSuccessStatusCode();
        //    string respString = await response.Content.ReadAsStringAsync();

        //    hmsg.Dispose();
        //    response.Dispose();

        //    VKAPIResponse<T> apiResponse = JsonConvert.DeserializeObject<VKAPIResponse<T>>(respString);
        //    if (apiResponse.Error != null) throw apiResponse.Error;
        //    if (apiResponse.ExecuteErrors != null) throw new APIExecuteException(apiResponse.ExecuteErrors);
        //    return apiResponse.Response;
        //}

        private static async Task<List<VKAPIResponse>> CallBatchAsync(List<VKAPIMethod> methods)
        {
            ArgumentNullException.ThrowIfNull(methods);
            if (methods.Count == 0) return new List<VKAPIResponse>();

            if (httpClient.DefaultRequestHeaders.Authorization == null)
                httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

            var payload = new
            {
                requests = methods.Select((m, i) => new
                {
                    id = i.ToString(),
                    method = m.Method,
                    @params = m.Parameters ?? new Dictionary<string, string>()
                }).ToList()
            };

            string json = JsonConvert.SerializeObject(payload);

            using var hmsg = new HttpRequestMessage(HttpMethod.Post, new Uri("https://internal.api.vk.com/method/batch.call?v=5.291"))
            {
                Version = new Version(2, 0)
            };

            if (!string.IsNullOrEmpty(_userAgent)) hmsg.Headers.Add("User-Agent", _userAgent);
            if (_useLegoAppearance) hmsg.Headers.Add("X-LEGO-REDESIGN", "1");
            hmsg.Content = new StringContent(json, Encoding.UTF8, "application/json");

            using var response = await httpClient.SendAsync(hmsg);
            response.EnsureSuccessStatusCode();
            string respString = await response.Content.ReadAsStringAsync();

            JObject root = JObject.Parse(respString);

            if (root["error"] is JToken topError && topError.Type != JTokenType.Null)
                throw topError.ToObject<APIException>();

            var results = new VKAPIResponse[methods.Count];

            if (root["responses"] is JArray items)
            {
                foreach (JToken item in items)
                {
                    if (!int.TryParse(item["id"]?.ToString(), out int index) || index < 0 || index >= methods.Count)
                        continue;

                    var result = new VKAPIResponse();
                    JToken body = item["body"];

                    if (body?["error"] is JToken err && err.Type != JTokenType.Null)
                    {
                        result.Error = err.ToObject<APIException>();
                    }
                    else if (body?["response"] is JToken resp && resp.Type != JTokenType.Null)
                    {
                        result.Response = resp.ToObject(methods[index].ResponseType);
                    }

                    results[index] = result;
                }
            }

            return results.ToList();
        }

        #endregion
    }
}