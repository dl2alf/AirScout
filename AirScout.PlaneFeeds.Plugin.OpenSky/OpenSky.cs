using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Reflection;
using System.ComponentModel.Composition;
using System.ComponentModel;
using System.Globalization;
using AirScout.PlaneFeeds.Plugin.MEFContract;
using System.Diagnostics;
using System.Net;
using System.IO;
using System.Web.Script.Serialization;
using System.Xml.Linq;
using System.Xml.Serialization;
using System.Collections;
using Newtonsoft.Json;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using Newtonsoft.Json.Linq;
using System.Runtime.InteropServices;

//TODO: Rename namespace to a name of your choice
namespace AirScout.PlaneFeeds.Plugin.OpenSky
{

    //TODO: Rename settings class to a name of your choice
    //      Add any persistant setting here
    //      Use [Browsable(true/false)] to present the setting to the user and allow changes or not
    //      Use [CategoryAttribute("<description")] to group settings to categories
    //      Use [DescriptionAttribute("<description")] to add a description to this setting
    //      Use [DefaultValue(<value>)] to set a default value for this setting
    //      Use [XmlIgnore] if you don't want this setting to be ex-/imported, but stiil stored in settings file
    //      Example:
    //              [CategoryAttribute("Web Feed")]
    //              [DescriptionAttribute("Timeout for loading the site.")]
    //              [DefaultValue(30)]
    //              [XmlIgnore]
    //              public int Timeout { get; set; }


    /// <summary>
    /// Keeps all persistant settings of plugin
    /// </summary>
    public class OpenSkySettings
    {
        [Browsable(false)]
        [DefaultValue("")]
        [XmlIgnore]
        public string DisclaimerAccepted { get; set; }

        [Browsable(true)]
        [CategoryAttribute("Web Feed")]
        [DescriptionAttribute("Save downloaded JSON to file")]
        [DefaultValue(false)]
        [XmlIgnore]
        public bool SaveToFile { get; set; }

        [Browsable(true)]
        [CategoryAttribute("Web Feed")]
        [DescriptionAttribute("Base URL for website.")]
        [DefaultValue("https://opensky-network.org/api/states/all")]

        public string URL { get; set; }

        [Browsable(true)]
        [CategoryAttribute("Web Feed")]
        [DescriptionAttribute("Cycle for fetching plane positions [sec].")]
        [DefaultValue(90)]
        [XmlIgnore]
        public int Cycle { get; set; }

        [Browsable(true)]
        [CategoryAttribute("Web Feed")]
        [DescriptionAttribute("URL for obtaining an OAuth2 access token")]
        [DefaultValue("https://auth.opensky-network.org/auth/realms/opensky-network/protocol/openid-connect/token")]
        public string OAuthTokenURL { get; set; }

        [Browsable(true)]
        [CategoryAttribute("Web Feed")]
        [DescriptionAttribute("Client ID for OAuth2 (blank for anonymous)")]
        [DefaultValue("")]
        public string OAuthClientID { get; set; }

        [Browsable(true)]
        [CategoryAttribute("Web Feed")]
        [DescriptionAttribute("Password for OAuth2 (blank for anonymous)")]
        [DefaultValue("")]
        [PasswordPropertyText(true)]
        public string OAuthSecret { get; set; }


        public OpenSkySettings()
        {
            Default();
            Load(true);
            // TODO:
        }

        // Methods für Load/Dave/Default, don't change!

        #region Load/Save/Default

        /// <summary>
        /// Sets all properties to their default value according to the [DefaultValue=] attribute
        /// </summary>
        public void Default()
        {
            // set all properties to their default values according to definition in [DeafultValue=]
            foreach (var p in this.GetType().GetProperties())
            {
                try
                {
                    // initialize all properties with default value if set
                    if (Attribute.IsDefined(p, typeof(DefaultValueAttribute)))
                    {
                        p.SetValue(this, ((DefaultValueAttribute)Attribute.GetCustomAttribute(
                            p, typeof(DefaultValueAttribute)))?.Value, null);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine("[" + this.GetType().Name + "]: Cannot set default value of: " + p.Name + ", " + ex.Message);
                }
            }
        }

        /// <summary>
        /// Loads settings from a XML-formatted configuration file into settings.
        /// </summary>
        /// <param name="loadall">If true, ignore the [XmlIgnore] attribute, e.g. load all settings available in the file.<br>If false, load only settings without [XmlIgore] attrbute.</br></param>
        /// <param name="filename">The filename of the settings file.</param>
        public void Load(bool loadall, string filename = "")
        {
            // use standard filename if empty
            // be careful because Linux file system is case sensitive
            if (String.IsNullOrEmpty(filename))
                filename = new Uri(Assembly.GetExecutingAssembly().GetName().CodeBase.Replace(".dll", ".cfg").Replace(".DLL", ".CFG")).LocalPath;
            // do nothing if file not exists
            if (!File.Exists(filename))
                return;
            try
            {
                string xml = "";
                using (StreamReader sr = new StreamReader(File.OpenRead(filename)))
                {
                    xml = sr.ReadToEnd();
                }
                XDocument xdoc = XDocument.Parse(xml);
                PropertyInfo[] properties = this.GetType().GetProperties();
                foreach (PropertyInfo p in properties)
                {
                    if (!loadall)
                    {
                        // check on XmlIgnore attribute, skip if set
                        object[] attr = p.GetCustomAttributes(typeof(XmlIgnoreAttribute), false);
                        if (attr.Length > 0)
                            continue;
                    }
                    try
                    {
                        // get matching element
                        XElement typenode = xdoc.Element(this.GetType().Name);
                        if (typenode != null)
                        {
                            XElement element = typenode.Element(p.Name);
                            if (element != null)
                                p.SetValue(this, Convert.ChangeType(element.Value, p.PropertyType), null);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("[" + this.GetType().Name + "]: Error while loading property[" + p.Name + " from " + filename + ", " + ex.Message);
                    }
                }

                // correct URL with V1.4.2.1 automatically
                // (superseded: the V1.4.7.0 correction below restores the host this rewrite replaced)

                // NASTY!!! correct URL with V1.4.4.0 automatically
                // detect with searching for new parameter in XML
                if (!xml.Contains("OAuthClientID"))
                {
                    // cleanup URL parameter as they may not work anymore
                    this.URL = "https://api.opensky-network.org/api/states/all";
                    this.Save(true);

                    Console.WriteLine("OpenSky Plugin: cleaning up URL to: " + this.URL);
                }

                // correct URL with V1.4.7.0 automatically
                // replace only the legacy authority at the start of the URL, keep all other bytes
                this.URL = CanonicalizeURL(this.URL);
                this.Save(true);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[" + this.GetType().Name + "]: Cannot load settings from " + filename + ", " + ex.Message);
            }


        }

        /// <summary>
        /// Replaces the legacy authority https://api.opensky-network.org (default port, /api/ path prefix)
        /// at the start of the URL with https://opensky-network.org.
        /// Path, query, fragment and template tokens are preserved byte by byte.
        /// The same text anywhere else in the URL is left untouched.
        /// </summary>
        public static string CanonicalizeURL(string url)
        {
            const string legacyauthority = "https://api.opensky-network.org";
            if (!String.IsNullOrEmpty(url) && url.StartsWith(legacyauthority + "/api/", StringComparison.OrdinalIgnoreCase))
                return "https://opensky-network.org" + url.Substring(legacyauthority.Length);
            return url;
        }

        /// <summary>
        /// Saves settings from settings into a XML-formatted configuration file
        /// </summary>
        /// <param name="saveall">If true, ignore the [XmlIgnore] attribute, e.g. save all settings.<br>If false, save only settings without [XmlIgore] attrbute.</param>
        /// <param name="filename">The filename of the settings file.</param>
        public void Save(bool saveall, string filename = "")
        {
            // use standard filename if empty
            // be careful because Linux file system is case sensitive
            if (String.IsNullOrEmpty(filename))
                filename = new Uri(Assembly.GetExecutingAssembly().GetName().CodeBase.Replace(".dll", ".cfg").Replace(".DLL", ".CFG")).LocalPath;
            // store the canonical endpoint, also for values edited in the settings dialog
            this.URL = CanonicalizeURL(this.URL);
            XmlAttributeOverrides overrides = new XmlAttributeOverrides();
            if (saveall)
            {
                // ovverride the XmlIgnore attributes to get all serialized
                PropertyInfo[] properties = this.GetType().GetProperties();
                foreach (PropertyInfo p in properties)
                {
                    XmlAttributes attribs = new XmlAttributes { XmlIgnore = false };
                    overrides.Add(this.GetType(), p.Name, attribs);
                }
            }
            try
            {
                using (StreamWriter sw = new StreamWriter(File.Create(filename)))
                {
                    XmlSerializer s = new XmlSerializer(this.GetType(), overrides);
                    s.Serialize(sw, this);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("[" + this.GetType().Name + "]: Cannot save settings to " + filename + ", " + ex.Message);
            }
        }

    }

    #endregion


    //TODO: Rename plugin class to a name of yout choice

    /// <summary>
    /// Holds the plane feed plugin class
    /// </summary>
    [Export(typeof(IPlaneFeedPlugin))]
    [ExportMetadata("Name", "PlaneFeedPlugin")]
    public class OpenSkyPlugin : IPlaneFeedPlugin
    {
        private OpenSkySettings Settings = new OpenSkySettings();

        // start of interface

        //TODO: Change return values so that they represent plugin's functionality
        #region Interface

        public string Name
        {
            get
            {
                return "[WebFeed]           OpenSky";
            }
        }
        public string Version
        {
            get
            {
                return Assembly.GetExecutingAssembly().GetName().Version.ToString();
            }
        }

        public string Info
        {
            get
            {
                return "Web feed from the OpenSky Network.\n" +
                    "For details see https://opensky-network.org.\n\n" +
                    "As this is a community network, please consider to run a personal ADSB-receiver and to contribute your data to this network.\n\n" +
                    "The number of requests is limited. Each single request counts 4 credits.\n" +
                    "The daily limit for anonymous users is 400, for registerd users 4000 credits.\n" +
                    "The authentication for registered users has changed to OAuth2. Username/Password will not work anymore.\n" +
                    "To get new credentials, go the website, create an account and download your client ID and client secret there.";
            }
        }
        public bool HasSettings
        {
            get
            {
                return true;
            }
        }

        public bool CanImport
        {
            get
            {
                return false;
            }
        }

        public bool CanExport
        {
            get
            {
                return false;
            }
        }

        public string Disclaimer
        {
            get
            {
                return "";
            }
        }

        public string DisclaimerAccepted
        {
            get
            {
                return Settings.DisclaimerAccepted;
            }
            set
            {
                Settings.DisclaimerAccepted = value;
            }
        }

        public void ResetSettings()
        {
            Settings.Default();
        }

        public void LoadSettings()
        {
            Settings.Load(true);
        }

        public void SaveSettings()
        {
            Settings.Save(true);
        }

        public object GetSettings()
        {
            return this.Settings;
        }

        public void ImportSettings()
        {
            // nothing to do
        }

        public void ExportSettings()
        {
            // nothing to do
        }

        public void Start(PlaneFeedPluginArgs args)
        {
            // add code for startup here
        }

        private string GetAccessToken()
        {
            using (var client = new HttpClient())
            {
                var authHeader = Convert.ToBase64String(Encoding.UTF8.GetBytes(Settings.OAuthClientID + ":" + Settings.OAuthSecret));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", authHeader);

                var content = new StringContent("grant_type=client_credentials", Encoding.UTF8, "application/x-www-form-urlencoded");

                var response = client.PostAsync(Settings.OAuthTokenURL, content).Result;
                response.EnsureSuccessStatusCode();

                var responseContent = response.Content.ReadAsStringAsync().Result;
                var json = JsonDocument.Parse(responseContent);
                return json.RootElement.GetProperty("access_token").GetString();
            }
        }

        public PlaneFeedPluginPlaneInfoList GetPlanes(PlaneFeedPluginArgs args)
        {
            // intialize variables
            VarConverter VC = new VarConverter();
            VC.AddVar("APPDIR", args.AppDirectory);
            VC.AddVar("DATADIR", args.AppDataDirectory);
            VC.AddVar("LOGDIR", args.LogDirectory);
            VC.AddVar("DATABASEDIR", args.DatabaseDirectory);
            VC.AddVar("MINLAT", args.MinLat);
            VC.AddVar("MAXLAT", args.MaxLat);
            VC.AddVar("MINLON", args.MinLon);
            VC.AddVar("MAXLON", args.MaxLon);
            VC.AddVar("MINALTM", args.MinAlt);
            VC.AddVar("MAXALTM", args.MaxAlt);
            VC.AddVar("MINALTFT", (int)UnitConverter.m_ft((double)args.MinAlt));
            VC.AddVar("MAXALTFT", (int)UnitConverter.m_ft((double)args.MaxAlt));
            // initialize plane info list
            PlaneFeedPluginPlaneInfoList planes = new PlaneFeedPluginPlaneInfoList();
            string json = "";
            // calculate url and get json
            String url = VC.ReplaceAllVars(Settings.URL);
            // request the configured coverage box from the exact stock endpoint only
            if (url == "https://opensky-network.org/api/states/all")
            {
                url = url + "?lamin=" + args.MinLat.ToString(CultureInfo.InvariantCulture) +
                    "&lomin=" + args.MinLon.ToString(CultureInfo.InvariantCulture) +
                    "&lamax=" + args.MaxLat.ToString(CultureInfo.InvariantCulture) +
                    "&lomax=" + args.MaxLon.ToString(CultureInfo.InvariantCulture);
            }
            Console.WriteLine("[" + this.GetType().Name + "]: Creating web request: " + url);
            DateTime downloadstart = DateTime.UtcNow;
            if (!String.IsNullOrEmpty(Settings.OAuthClientID) && !String.IsNullOrEmpty(Settings.OAuthSecret))
            {
                using (var client = new HttpClient())
                {
                    var token = GetAccessToken();
                    // never print the access token
                    Console.WriteLine("Received access token.");
                    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                    var response = client.GetAsync(url).Result;
                    response.EnsureSuccessStatusCode();

                    json = response.Content.ReadAsStringAsync().Result;
                }
            }
            else
            {
                using (var client = new WebClient())
                {
                    json = client.DownloadString(url);
                }
            }

            Console.WriteLine("[" + this.GetType().Name + "]: Content downloaded, " + (DateTime.UtcNow - downloadstart).TotalMilliseconds.ToString("F0") + "ms.");

            // check for errors
            if (!json.StartsWith("{"))
            {
                // report a fixed category only, never the response text
                throw new Exception("Invalid response: not a JSON object (" + json.Length.ToString() + " characters).");
            }
            // save raw data to file if enabled
            if (Settings.SaveToFile)
            {
                using (StreamWriter sw = new StreamWriter(args.TmpDirectory + Path.DirectorySeparatorChar + this.GetType().Name + "_" + DateTime.UtcNow.ToString("yyyy-MM-dd HH_mm_ss") + ".json"))
                {
                    sw.WriteLine(json);
                }
            }
            Console.WriteLine("[" + this.GetType().Name + "]: Analyzing data");
            //            JavaScriptSerializer js = new JavaScriptSerializer();
            //            dynamic root = js.Deserialize<dynamic>(json);
            dynamic root = JsonConvert.DeserializeObject(json);
            try
            {
                // analyze json string for planes data
                // get the planes position list
                var aclist = root["states"];
                if (aclist != null)
                {
                    foreach (var ac in aclist)
                    {
                        try
                        {
                            // different handling of reading JSON between Windows (Array) & Linux (ArrayList)
                            // access to data values itself is the same
                            int len = 0;
                            len = ac.Count;
                            // skip if too few fields in record
                            if (len < 17)
                                continue;
                            PlaneFeedPluginPlaneInfo plane = new PlaneFeedPluginPlaneInfo();
                            // get hex first
                            plane.Hex = ReadPropertyString(ac, 0).ToUpper().Trim();
                            // get callsign
                            // a null callsign (no identification transmitted yet) maps to an empty identifier
                            string call = ReadPropertyString(ac, 1);
                            plane.Call = (call != null) ? call.ToUpperInvariant().Trim() : "";
                            // get position
                            plane.Lon = ReadPropertyDouble(ac, 5);
                            plane.Lat = ReadPropertyDouble(ac, 6);
                            // get altitude (provided in m --> convert to ft)
                            plane.Alt = UnitConverter.m_ft(ReadPropertyDouble(ac, 13));
                            // get track
                            plane.Track = ReadPropertyDouble(ac, 10);
                            // get speed (provided in m/s --> convert to kts)
                            plane.Speed = UnitConverter.ms_kts(ReadPropertyDouble(ac, 9));
                            // registration is not provided
                            plane.Reg = "";
                            // get position timestamp in sec
                            // read as checked signed 64-bit epoch seconds (not limited to 32 bit)
                            long l = ReadPropertyLong(ac, 3);
                            if (l != long.MinValue)
                            {
                                DateTime timestamp = new System.DateTime(1970, 1, 1, 0, 0, 0, 0);
                                timestamp = timestamp.AddSeconds(l);
                                plane.Time = timestamp;
                            }
                            else
                            {
                                // skip plane if no valid timestamp found
                                continue;
                            }
                            // get type info
                            // the state vector does not carry an ICAO type (index 5 is the longitude), leave it to enrichment
                            plane.Type = "";

                            // discard planes on ground
                            bool onground = ReadPropertyBool(ac, 8);
                            if (onground)
                                continue;

                            // discard planes stopped
                            if (plane.Speed <= 0)
                                continue;

                            //Console.WriteLine(plane.Hex + ": " + cat + "-->" + plane.Category);

                            planes.Add(plane);
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine("[" + System.Reflection.MethodBase.GetCurrentMethod().Name + "]" + ex.Message);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine("[" + System.Reflection.MethodBase.GetCurrentMethod().Name + "]" + ex.Message);
            }
            Console.WriteLine("[" + this.GetType().Name + "]: Returning " + planes.Count + " planes");
            return planes;
        }

        public void Stop(PlaneFeedPluginArgs args)
        {
            // add code for stopping here
        }

        #endregion

        // End of interface


        // ************************************* Helpers ****************************************************

        private string ReadPropertyString(dynamic o, int propertyindex)
        {
            string s = null;
            try
            {
                s = o[propertyindex];
            }
            catch (Exception ex)
            {
                // do nothing if something went wrong
                Console.WriteLine("[ReadPropertyString]: " + ex.ToString());
            }
            return s;
        }

        private int ReadPropertyInt(dynamic o, int propertyindex)
        {
            int i = int.MinValue;
            try
            {
                double d = ReadPropertyDouble(o, propertyindex);
                if ((d != double.MinValue) && (d >= int.MinValue) && (d <= int.MaxValue))
                    i = (int)d;
            }
            catch
            {
                // do nothing if something went wrong
            }
            return i;
        }

        private long ReadPropertyLong(dynamic o, int propertyindex)
        {
            long l = long.MinValue;
            try
            {
                double d = ReadPropertyDouble(o, propertyindex);
                if ((d != double.MinValue) && !double.IsNaN(d) && (d > long.MinValue) && (d < long.MaxValue))
                    l = checked((long)d);
            }
            catch
            {
                // do nothing if something went wrong
            }
            return l;
        }

        private double ReadPropertyDouble(dynamic o, int propertyindex)
        {
            double d = double.MinValue;
            try
            {
                string s = o[propertyindex].ToString(CultureInfo.InvariantCulture).Trim();
                // check for special values
                if (String.IsNullOrEmpty(s))
                    d = double.MinValue;
                else if (s.ToUpperInvariant().StartsWith("-INF"))
                    d = double.MinValue;
                else if (s.ToUpperInvariant().StartsWith("+INF"))
                    d = double.MaxValue;
                else if (s.ToUpperInvariant().StartsWith("NAN"))
                    d = double.NaN;
                else if (s.ToUpperInvariant().StartsWith("NULL"))
                    d = double.NaN;
                else
                    d = double.Parse(s, CultureInfo.InvariantCulture);
            }
            catch (Exception ex)
            {
                // do nothing if something went wrong
                Console.WriteLine("[ReadPropertyDouble] got invalid value = \"" + o[propertyindex].ToString() + "\": " + ex.ToString());
            }
            return d;
        }

        private bool ReadPropertyBool(dynamic o, int propertyindex)
        {
            bool b = false;
            try
            {
                string s = o[propertyindex].ToString();
                b = s.ToLower() == "true";
            }
            catch (Exception ex)
            {
                // do nothing if something went wrong
                Console.WriteLine("[ReadPropertyBool]: " + ex.ToString());
            }
            return b;
        }

    }

    public static class UnitConverter
    {
        public static double ft_m(double feet)
        {
            return feet / 3.28084;
        }

        public static double m_ft(double m)
        {
            return m * 3.28084;
        }

        public static double kts_kmh(double kts)
        {
            return kts * 1.852;
        }

        public static double kmh_kts(double kmh)
        {
            return kmh / 1.852;
        }

        public static double ms_kts(double ms)
        {
            return ms * 3.6 / 1.852;
        }

        public static double km_mi(double km)
        {
            return km * 1.609;
        }

        public static double mi_km(double mi)
        {
            return mi / 1.609;
        }
    }

    public class VarConverter : Dictionary<string, object>
    {
        public readonly char VarSeparator = '%';

        public void AddVar(string var, object value)
        {
            // adds a new var<>value pair to dictionary
            object o;
            if (this.TryGetValue(var, out o))
            {
                // item found --> update value
                o = value;
            }
            else
            {
                // item not found --> add new
                this.Add(var, value);
            }
        }

        public object GetValue(string var)
        {
            // finds a var in dictionary and returns its value
            object o;
            if (this.TryGetValue(var, out o))
            {
                // item found --> return value
                return o;
            }
            // item not found --> return null
            return null;
        }

        public string ReplaceAllVars(string s)
        {
            // check for var separotors first
            if (s.Contains(VarSeparator))
            {
                // expand only supported %NAME% tokens and copy every other character verbatim
                // percent escapes (%HH) are copied as indivisible sequences and are never decoded or re-encoded
                StringBuilder sb = new StringBuilder();
                int i = 0;
                while (i < s.Length)
                {
                    if (s[i] == VarSeparator)
                    {
                        // try a supported var identifier first
                        int end = s.IndexOf(VarSeparator, i + 1);
                        object o;
                        if ((end > i + 1) && this.TryGetValue(s.Substring(i + 1, end - i - 1).ToUpper(), out o))
                        {
                            // convert floating points with invariant culture info
                            if (o.GetType() == typeof(double))
                                sb.Append(((double)o).ToString(CultureInfo.InvariantCulture));
                            else if (o.GetType() == typeof(float))
                                sb.Append(((float)o).ToString(CultureInfo.InvariantCulture));
                            else
                                sb.Append(o.ToString());
                            i = end + 1;
                            continue;
                        }
                        // keep a percent escape as one unit
                        if ((i + 2 < s.Length) && Uri.IsHexDigit(s[i + 1]) && Uri.IsHexDigit(s[i + 2]))
                        {
                            sb.Append(s, i, 3);
                            i += 3;
                            continue;
                        }
                    }
                    sb.Append(s[i]);
                    i++;
                }
                s = sb.ToString();
            }
            return s;
        }

    }

}
