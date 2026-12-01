using Newtonsoft.Json;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;

namespace VKConversationStylesGenerator
{
    public class OutputStyles : ExecStylesResponse
    {
        [JsonProperty("creation_timestamp")]
        public long CreationTimestamp { get; set; }

        [JsonProperty("names")]
        public Dictionary<string, List<StyleLang>> Names { get; set; }
    }

    public class Program
    {

        // TODO: messages.getConversationStyles has "extended_styles" parameter
        // that allowing to return both appearances and backgrounds in one request.
        static string execBaseCode = @"
var forks = {
  '1': fork(API.messages.getAppearances({show_hidden: ""1""})),
  '2': fork(API.messages.getBackgrounds({show_hidden: ""1""})),
  '3': fork(API.messages.getConversationStyles({show_hidden: ""1""}))
};
var r = {
  'appearances': wait(forks['1']),
  'backgrounds': wait(forks['2']),
  'styles': wait(forks['3'])
};
return {
  'appearances': r.appearances.appearances,
  'backgrounds': r.backgrounds.backgrounds,
  'styles': r.styles.items,
};
";

        static string execLangCode = @"
var forks = {
  '1': fork(API.messages.getConversationStylesLang({""lang"":""en""})),
  '2': fork(API.messages.getConversationStylesLang({""lang"":""ru""})),
  '3': fork(API.messages.getConversationStylesLang({""lang"":""uk""})),
  '4': fork(API.messages.getConversationStylesLang({""lang"":""az""})),
};
var r = {
  'lang_en': wait(forks['1']),
  'lang_ru': wait(forks['2']),
  'lang_uk': wait(forks['3']),
  'lang_az': wait(forks['4']),
};
return {
  'en': r.lang_en.styles,
  'ru': r.lang_ru.styles,
  'uk': r.lang_uk.styles,
  'az': r.lang_az.styles
};
";

        static string _outputPath = Environment.CurrentDirectory + Path.DirectorySeparatorChar;
        static string _accessToken;
        static bool _removeUnnecessaryBackgrounds = false;
        static bool _useLegoAppearance = false;
        static string _userAgent = string.Empty;
        static string _backgroundsURLPath = string.Empty;

        static ExecStylesResponse _stylesInfo;
        static Dictionary<string, List<StyleLang>> _names;
        static List<string> _failedBackgrounds = new List<string>();

        static void Main(string[] args)
        {
            var ver = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion;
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
#endif

            if (string.IsNullOrWhiteSpace(_accessToken)) WriteInstructionAndQuit();
            if (Path.EndsInDirectorySeparator(_outputPath)) _outputPath = Path.Combine(_outputPath, "chat_styles.json");
            Console.WriteLine($"Output file is {_outputPath}");
            Console.WriteLine($"Remove unnecessary backgrounds: {_removeUnnecessaryBackgrounds}");
            Console.WriteLine($"Pretend that the \"Lego\" design is enabled: {_useLegoAppearance}");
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
                Dictionary<string, string> parameters = new Dictionary<string, string> {
                    { "code", execBaseCode }
                };
                _stylesInfo = await CallAPIMehodAsync<ExecStylesResponse>("execute", parameters);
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
                Dictionary<string, string> parameters = new Dictionary<string, string> {
                    { "code", execLangCode }
                };
                _names = await CallAPIMehodAsync<Dictionary<string, List<StyleLang>>>("execute", parameters);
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
                        var background = _stylesInfo.Backgrounds.Where(b => b.Id == style.BackgroundId).FirstOrDefault();
                        if (background != null) necessary.Add(background);
                    }
                    _stylesInfo.Backgrounds = necessary;
                }

                // Download backgrounds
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

                Console.Write("Building and saving styles to file... ");
                var output = new OutputStyles
                {
                    CreationTimestamp = DateTimeOffset.Now.ToUnixTimeSeconds(),
                    Appearances = _stylesInfo.Appearances,
                    Backgrounds = _stylesInfo.Backgrounds,
                    Styles = _stylesInfo.Styles,
                    Names = _names
                };

                string json = JsonConvert.SerializeObject(output, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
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

        private static async Task<T> CallAPIMehodAsync<T>(string method, Dictionary<string, string> parameters = null)
        {
            if (parameters == null) parameters = new Dictionary<string, string>();
            parameters.Add("v", "5.299");

            if (httpClient.DefaultRequestHeaders.Authorization == null)
                httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

            HttpRequestMessage hmsg = new HttpRequestMessage(HttpMethod.Post, new Uri($"https://api.vk.ru/method/{method}"));
            if (!string.IsNullOrEmpty(_userAgent)) hmsg.Headers.Add("User-Agent", _userAgent);
            if (_useLegoAppearance) hmsg.Headers.Add("X-LEGO-REDESIGN", "1");

            hmsg.Content = new FormUrlEncodedContent(parameters);

            var response = await httpClient.SendAsync(hmsg);
            response.EnsureSuccessStatusCode();
            string respString = await response.Content.ReadAsStringAsync();

            hmsg.Dispose();
            response.Dispose();

            VKAPIResponse<T> apiResponse = JsonConvert.DeserializeObject<VKAPIResponse<T>>(respString);
            if (apiResponse.Error != null) throw apiResponse.Error;
            if (apiResponse.ExecuteErrors != null) throw new APIExecuteException(apiResponse.ExecuteErrors);
            return apiResponse.Response;
        }

        #endregion
    }
}