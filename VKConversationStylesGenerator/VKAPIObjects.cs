using Newtonsoft.Json;
using System.Runtime.InteropServices;

namespace VKConversationStylesGenerator
{

    #region Appearance

    public sealed class Gradient
    {
        [JsonProperty("angle")]
        public int Angle { get; set; }

        [JsonProperty("colors")]
        public List<string> Colors { get; set; }
    }

    public sealed class AppearanceColors
    {
        [JsonProperty("bubble_gradient")]
        public Gradient BubbleGradient { get; set; }

        [JsonProperty("accent_color")]
        public string AccentColor { get; set; }

        [JsonProperty("header_tint")]
        public string HeaderTint { get; set; }

        [JsonProperty("overlay_tint")]
        public string OverlayTint { get; set; }

        [JsonProperty("write_bar_tint")]
        public string WriteBarTint { get; set; }
    }

    public sealed class Appearance
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("sort")]
        public int Sort { get; set; }

        [JsonProperty("light")]
        public AppearanceColors Light { get; set; }

        [JsonProperty("dark")]
        public AppearanceColors Dark { get; set; }

        [JsonProperty("is_hidden")]
        public bool IsHidden { get; set; }
    }

    public sealed class GetAppearancesResponse
    {
        [JsonProperty("appearances")]
        public List<Appearance> Appearances { get; set; }
    }

    #endregion

    #region Background

    public class BackgroundSource
    {
        [JsonProperty("url")]
        public string Url { get; set; }

        [JsonProperty("width")]
        public double Width { get; set; }

        [JsonProperty("height")]
        public double Height { get; set; }
    }

    public sealed class VectorBackgroundSource : BackgroundSource
    {
        [JsonProperty("opacity")]
        public double Opacity { get; set; }
    }

    public sealed class ColorEllipse
    {
        [JsonProperty("x")]
        public double X { get; set; }

        [JsonProperty("y")]
        public double Y { get; set; }

        [JsonProperty("color")]
        public string Color { get; set; }

        [JsonProperty("radius_x")]
        public double RadiusX { get; set; }

        [JsonProperty("radius_y")]
        public double RadiusY { get; set; }
    }

    public sealed class Blur
    {
        [JsonProperty("color")]
        public string Color { get; set; }

        [JsonProperty("opacity")]
        public double Opacity { get; set; }

        [JsonProperty("radius")]
        public double Radius { get; set; }
    }

    public sealed class VectorBackground
    {
        [JsonProperty("svg")]
        public VectorBackgroundSource SVG { get; set; }

        [JsonProperty("color_ellipses")]
        public List<ColorEllipse> ColorEllipses { get; set; }

        [JsonProperty("gradient")]
        public Gradient Gradient { get; set; }

        [JsonProperty("blur")]
        public Blur Blur { get; set; }
    }

    public sealed class BackgroundSources
    {
        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("vector")]
        public VectorBackground Vector { get; set; }

        [JsonProperty("raster")]
        public BackgroundSource Raster { get; set; }
    }

    public sealed class Background
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("sort")]
        public int Sort { get; set; }

        [JsonProperty("light")]
        public BackgroundSources Light { get; set; }

        [JsonProperty("dark")]
        public BackgroundSources Dark { get; set; }

        [JsonProperty("is_hidden")]
        public bool IsHidden { get; set; }
    }

    public sealed class GetBackgroundsResponse
    {
        [JsonProperty("backgrounds")]
        public List<Background> Backgrounds { get; set; }
    }

    #endregion

    public sealed class Style
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("sort")]
        public int Sort { get; set; }

        [JsonProperty("appearance_id")]
        public string AppearanceId { get; set; }

        [JsonProperty("background_id")]
        public string BackgroundId { get; set; }

        [JsonProperty("is_hidden")]
        public bool IsHidden { get; set; }
    }

    public sealed class StyleLang
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("value")]
        public string Value { get; set; }
    }

    public sealed class GetStylesResponse
    {
        [JsonProperty("items")]
        public List<Style> Items { get; set; }
    }

    public sealed class GetStylesLangResponse
    {
        [JsonProperty("lang")]
        public string Lang { get; set; }

        [JsonProperty("styles")]
        public List<StyleLang> Styles { get; set; }
    }

    #region Core

    public sealed class APIException : Exception
    {
        [JsonProperty("error_code")]
        public int Code { get; set; }

        [JsonProperty("error_msg")]
        public new string Message { get; set; }

        [JsonProperty("method")]
        public string Method { get; set; }
    }

    //public sealed class APIExecuteException : Exception
    //{
    //    public new string Message { get; set; }

    //    public APIExecuteException(List<APIException> apiexs)
    //    {
    //        string output = "Multiple errors occured in execute code:";
    //        foreach (var apiex in CollectionsMarshal.AsSpan(apiexs))
    //        {
    //            output += $"\n{apiex.Method} — {apiex.Code}: {apiex.Message}";
    //        }
    //        Message = output;
    //    }
    //}

    //public class VKAPIResponse<T>
    //{

    //    [JsonProperty("response")]
    //    public T Response { get; set; }

    //    [JsonProperty("error")]
    //    public APIException Error { get; set; }

    //    [JsonProperty("execute_errors")]
    //    public List<APIException> ExecuteErrors { get; set; }
    //}

    #region Batch

    public abstract class VKAPIMethod
    {
        public string Method { get; set; }
        public Dictionary<string, string> Parameters { get; set; } = new();
        public Type ResponseType { get; protected set; }
    }

    public sealed class VKAPIMethod<T> : VKAPIMethod
    {
        public VKAPIMethod(string method, Dictionary<string, string> parameters = null)
        {
            Method = method;
            Parameters = parameters ?? new Dictionary<string, string>();
            ResponseType = typeof(T);
        }
    }

    public sealed class VKAPIResponse
    {
        public object Response { get; set; }
        public APIException Error { get; set; }

        public T GetResponse<T>()
        {
            if (Error != null) throw Error;
            return (T)Response;
        }
    }

    #endregion

    #endregion
}
