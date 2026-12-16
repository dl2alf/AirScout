using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.ComponentModel;
using System.IO;
using System.Reflection;

namespace LibADSB
{
    // contains all relevant ADSB-Info
    public class ADSBInfo
    {
        public DateTime Timestamp = DateTime.UtcNow;
        public string ICAO24 = "";
        public string Call = "";
        public double Lat = double.NaN;
        public double Lon = double.NaN;
        public int BaroAlt = int.MinValue;
        // direct geometric (GNSS) height from airborne position messages TC 20..22 [ft]
        public int GeoAlt = int.MinValue;
        public int GeoMinusBaro = int.MinValue;
        public int Heading = int.MinValue;
        public int Speed = int.MinValue;
        public AirbornePositionMsg LastEvenAirborne = null;
        public AirbornePositionMsg LastOddAirborne = null;
        public DateTime LastEvenTimestamp = DateTime.MinValue;
        public DateTime LastOddTimestamp = DateTime.MinValue;
        public DateTime LastPosTimestamp = DateTime.MinValue;
        public bool NICSupplementA = false;
        public int NumPos = 0;
        // receipt time of the last message of this aircraft (used for expiry)
        public DateTime LastSeen = DateTime.UtcNow;
        // revision of the position, incremented with every accepted position
        public long PosRevision = 0;
        // revision of the position which was last emitted successfully
        public long SentPosRevision = 0;

        public string ToCSV()
        {
            string s = "";
            s = s + this.Timestamp.ToString("yyyy-MM-dd HH:mm:ss,fff") + ";";
            s = s + (ICAO24 != null ? this.ICAO24 : "[null]") + ";";
            s = s + (Call != null ? this.Call : "[null]") + ";";
            s = s + this.Lat.ToString("F8") + ";";
            s = s + this.Lon.ToString("F8") + ";";
            s = s + this.BaroAlt.ToString() + ";";
            s = s + this.GeoMinusBaro.ToString() + ";";
            s = s + this.Heading.ToString() + ";";
            s = s + this.Speed.ToString() + ";";
            s = s + this.LastEvenTimestamp.ToString("yyyy-MM-dd HH:mm:ss,fff") + ";";
            s = s + this.LastOddTimestamp.ToString("yyyy-MM-dd HH:mm:ss,fff") + ";";
            s = s + this.LastPosTimestamp.ToString("yyyy-MM-dd HH:mm:ss,fff") + ";";
            s = s + this.NICSupplementA.ToString() + ";";
            s = s + this.NumPos.ToString() + ";";

            return s;
        }

    }

    public class ADSBDecoder : Object
    {
        [Browsable(false)]
        [DescriptionAttribute("Count of objects currently in list")]
        public int Count
        {
            get
            {
                return adsbinfos.Count;
            }
        }

        // time to live --> remove object after TTL is over
        private int ttl;

        private Dictionary<string, ADSBInfo> adsbinfos;

        private List<string> Watch = new List<string>();

        private string LogFileName = "";

        public ADSBDecoder()
            : this(5)
        {
        }

        public ADSBDecoder(int TTL)
        {
            ttl = TTL;
            adsbinfos = new Dictionary<string, ADSBInfo>();

            // create logfile
            //LogFileName = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "adsbwatch.csv");
            //try
            //{
            //    string header = "UTC;Procedure; Message; Raw Data;Info.Timestamp;Info.ICAO24;Info.Call;Info.Lat;Info.Lon;Info.BaroAlt;Info.GeoMinusBaro;" +
            //        "Info.Heading;Info.Speed;Info.;Info.LastEvenTimestamp;Info.LastOddTimestamp;Info.LastPosTimestamp;Info.NICSupplementA;Info.NumPos = 0\n";
            //    File.WriteAllText(LogFileName, header);
            //}
            //catch
            //{

            //}

        }

        private void Log(string procedure, string msg, string raw, ADSBInfo info)
        {
            //try
            //{
            //    msg = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss,fff") + ";" + procedure + ";" + msg + ";" + raw + ";" + (info != null ? info.ToCSV() : "[null]") + "\n";
            //    File.AppendAllText(LogFileName, msg);
            //}
            //catch
            //{

            //}
        }

        private string DecodeIdentificationMsg(ModeSReply msg, DateTime timestamp)
        {
            IdentificationMsg ident = (IdentificationMsg)msg;
            if (msg.ICAO24 == null)
            {
                Log("DecodeIdentificationMsg", "IdentifyMsg: No ICAO24 found.", "", null);
                return "IdentifyMsg: No ICAO24 found.";
            }
            string icao24 = BitConverter.ToString(msg.ICAO24).Replace("-", String.Empty);
            // check if ICAO is already stored in lookup table
            ADSBInfo info = null;
            if (!adsbinfos.TryGetValue(icao24, out info))
            {
                // no --> add new entry
                info = new ADSBInfo();
                info.ICAO24 = icao24;
                adsbinfos.Add(icao24, info);
            }
            // keep receipt time for expiry
            info.LastSeen = DateTime.UtcNow;
            // add call sign
            info.Call = ident.getIdentity();
            Log("DecodeIdentificationMsg", "[" + info.ICAO24 + "] IdentificationMsg received", msg.RawMessage, info);
            return "[" + info.ICAO24 + "] IdentificationMsg: Call=" + info.Call;
        }

        private string DecodeAirbornePositionMsg(ModeSReply msg, DateTime timestamp)
        {
            // Airborne position message --> we need subsequent messages to decode
            AirbornePositionMsg pos = (AirbornePositionMsg)msg;
            if (msg.ICAO24 == null)
            {
                Log("DecodeAirbornePositionMsg", "AirbornePositionMsg: No ICAO24 found.", msg.RawMessage, null);
                return "AirbornePositionMsg: No ICAO24 found.";
            }
            string icao24 = BitConverter.ToString(msg.ICAO24).Replace("-", String.Empty);
            // check if ICAO is already stored in lookup table
            ADSBInfo info = null;
            if (!adsbinfos.TryGetValue(icao24, out info))
            {
                // no --> add new entry
                info = new ADSBInfo();
                info.ICAO24 = icao24;
                adsbinfos.Add(icao24, info);
            }
            // keep receipt time for expiry
            info.LastSeen = DateTime.UtcNow;

            // adsbinfo found --> update information and calculate position
            // contains valid position?
            if (!pos.HasValidPosition)
            {
                // no --> return error meesage
                Log("DecodeAirbornePositionMsg", "No valid position found.", msg.RawMessage, info);
                return "[" + info.ICAO24 + "] AirbornePositionMsg: No valid position found.";
            }
            info.ICAO24 = icao24;
            info.NICSupplementA = pos.NICSupplementA;
            // position calculated before and not too old
            if (!double.IsNaN(info.Lat) && !double.IsNaN(info.Lon))
            {
                try
                {
                    // use local CPR
                    double[] localpos = pos.getLocalPosition(info.Lat, info.Lon);
                    // we have a pos --> store in info and update timestamp
                    info.Lat = localpos[0];
                    info.Lon = localpos[1];
                    if (pos.HasValidAltitude)
                    {
                        // store barometric and geometric height in separate slots
                        if (pos.IsBarometricAltitude)
                            info.BaroAlt = pos.Altitude;
                        else
                            info.GeoAlt = pos.Altitude;
                    }
                    info.Timestamp = timestamp;
                    info.PosRevision++;
                    info.NumPos++;
                    Log("DecodeAirbornePositionMsg", "Get local position, AirbornePositionMsg[TC" + pos.FormatTypeCode.ToString() + "]", msg.RawMessage, info);
                    return "[" + info.ICAO24 + "] AirbornePositionMsg[TC" + pos.FormatTypeCode.ToString() + "]: Lat= " + info.Lat.ToString("F8") + ", Lon=" + info.Lon.ToString("F8") + ", Alt= " + info.BaroAlt.ToString() + ", Time= " + info.Timestamp.ToString("HH:mm:ss.fff");
                }
                catch (Exception ex)
                {
                    Log("DecodeAirbornePositionMsg", "Get local position, Exception[" + ex.Message + "]", msg.RawMessage, info);
                    info.LastPosTimestamp = DateTime.MinValue;
                    info.NumPos = 0;
                }
            }
            Log("DecodeAirbornePositionMsg", "Valid position not calculated so far or outdated.", msg.RawMessage, info);
            info.LastPosTimestamp = DateTime.MinValue;
            info.NumPos = 0;

            // no position calculated before    
            if (pos.IsOddFormat)
            {
                try
                {
                    // odd message
                    info.LastOddAirborne = pos;
                    info.LastOddTimestamp = DateTime.UtcNow;
                    // check if even message was received before and not older than 10secs--> calculate global CPR
                    if ((info.LastEvenAirborne != null) && ((info.LastOddTimestamp - info.LastEvenTimestamp).TotalSeconds <= 10))
                    {
                        try
                        {
                            double[] globalpos = pos.getGlobalPosition(info.LastEvenAirborne);
                            // we have a position --> store in info and update timestamp
                            info.Lat = globalpos[0];
                            info.Lon = globalpos[1];
                            if (pos.HasValidAltitude)
                            {
                                // store barometric and geometric height in separate slots
                                if (pos.IsBarometricAltitude)
                                    info.BaroAlt = pos.Altitude;
                                else
                                    info.GeoAlt = pos.Altitude;
                            }
                            info.LastPosTimestamp = timestamp;
                            // timestamp the report with the observation time of the accepted position
                            info.Timestamp = timestamp;
                            info.PosRevision++;
                            info.NumPos++;
                            Log("DecodeAirbornePositionMsg", "Get global position from odd message, AirbornePositionMsg[TC" + pos.FormatTypeCode.ToString() + "]", msg.RawMessage, info);
                            return "[" + info.ICAO24 + "] AirbornePositionMsg[TC" + pos.FormatTypeCode.ToString() + "]: Lat= " + info.Lat.ToString("F8") + ", Lon=" + info.Lon.ToString("F8") + ", Alt= " + info.BaroAlt.ToString() + ", Time= " + info.Timestamp.ToString("HH:mm:ss.fff");
                        }
                        catch (Exception ex)
                        {
                            Log("DecodeAirbornePositionMsg", "Get global position from odd message, Exception[" + ex.Message + "]", msg.RawMessage, info);
                            info.LastPosTimestamp = DateTime.MinValue;
                            info.NumPos = 0;
                            return "[" + info.ICAO24 + "] AirbornePositionMsg: Error while decoding position";
                        }
                    }
 
                    Log("DecodeAirbornePositionMsg", "Get global position from odd message, no decoding possible yet" , msg.RawMessage, info);
                    return "[" + info.ICAO24 + "] AirbornePositionMsg: No decoding possible yet";
                }
                catch (Exception ex)
                {
                }
            }
            // even message
            info.LastEvenAirborne = pos;
            info.LastEvenTimestamp = DateTime.UtcNow;
            // check if odd message was received before and not older than 10secs --> calculate global CPR
            if ((info.LastOddAirborne != null) && ((info.LastEvenTimestamp - info.LastOddTimestamp).TotalSeconds <= 10))
            {
                try
                {
                    double[] globalpos = pos.getGlobalPosition(info.LastOddAirborne);
                    // we have a position --> store in info and update timestamp
                    info.Lat = globalpos[0];
                    info.Lon = globalpos[1];
                    if (pos.HasValidAltitude)
                    {
                        // store barometric and geometric height in separate slots
                        if (pos.IsBarometricAltitude)
                            info.BaroAlt = pos.Altitude;
                        else
                            info.GeoAlt = pos.Altitude;
                    }
                    info.LastPosTimestamp = timestamp;
                    // timestamp the report with the observation time of the accepted position
                    info.Timestamp = timestamp;
                    info.PosRevision++;
                    info.NumPos++;
                    Log("DecodeAirbornePositionMsg", "Get global position from even message, AirbornePositionMsg[TC" + pos.FormatTypeCode.ToString() + "]", msg.RawMessage, info);
                    return "[" + info.ICAO24 + "] AirbornePositionMsg[TC" + pos.FormatTypeCode.ToString() + "]: Lat= " + info.Lat.ToString("F8") + ", Lon=" + info.Lon.ToString("F8") + ", Alt= " + info.BaroAlt.ToString() + ", Time= " +info.Timestamp.ToString("HH:mm:ss.fff");
                }
                catch (Exception ex)
                {
                    Log("DecodeAirbornePositionMsg", "Get global position from even message, Exception[" + ex.Message + "]", msg.RawMessage, info);
                    info.LastPosTimestamp = DateTime.MinValue;
                    info.NumPos = 0;
                    return "[" + info.ICAO24 + "] AirbornePositionMsg: Error while decoding position";
                }
            }
            else
            {
                Log("DecodeAirbornePositionMsg", "Get global position from even message, no decoding possible yet", msg.RawMessage, info);
                return "[" + info.ICAO24 + "] AirbornePositionMsg:No decoding possible yet";
            }
        }

        private string DecodeAirspeedHeadingMsg(ModeSReply msg, DateTime timestamp)
        {
            AirspeedHeadingMsg heading = (AirspeedHeadingMsg)msg;
            if (msg.ICAO24 == null)
            {
                Log("DecodeAirspeedHeadingMsg", "AirspeedHeadingMsg: No ICAO24 found.", msg.RawMessage, null);
                return "AirspeedHeadingMsg: No ICAO24 found.";
            }

            string icao24 = BitConverter.ToString(msg.ICAO24).Replace("-", String.Empty);
            // check if ICAO is already stored in lookup table
            ADSBInfo info = null;
            if (!adsbinfos.TryGetValue(icao24, out info))
            {
                // no --> add new entry
                info = new ADSBInfo();
                info.ICAO24 = icao24;
                adsbinfos.Add(icao24, info);
            }
            // keep receipt time for expiry
            info.LastSeen = DateTime.UtcNow;
            // add information
            // airspeed and (magnetic) heading must not replace the ground speed and true ground track
            // used for position prediction --> only ground velocity messages update Speed and Heading
            if (heading.HasGeoMinusBaro)
                info.GeoMinusBaro = heading.GeoMinusBaro;
            else
                info.GeoMinusBaro = int.MinValue;

            Log("DecodeAirspeedHeadingMsg", "AirspeedHeadingMsg reveceived", msg.RawMessage, info);
            return "[" + info.ICAO24 + "] AirspeedHeadingMsg: Speed=" + info.Speed.ToString() + ", Heading= " + info.Heading.ToString() + ", GeoMinusBaro=" + info.GeoMinusBaro.ToString();
        }

        private string DecodeVelocityOverGroundMsg(ModeSReply msg, DateTime timestamp)
        {
            VelocityOverGroundMsg velocity = (VelocityOverGroundMsg)msg;
            if (msg.ICAO24 == null)
            {
                Log("DecodeVelocityOverGroundMsg", "VelocityOverGroundMsg: No ICAO24 found.", msg.RawMessage, null);
                return "VelocityOverGroundMsg: No ICAO24 found.";
            }
            string icao24 = BitConverter.ToString(msg.ICAO24).Replace("-", String.Empty);
            // check if ICAO is already stored in lookup table
            ADSBInfo info = null;
            if (!adsbinfos.TryGetValue(icao24, out info))
            {
                // no --> add new entry
                info = new ADSBInfo();
                info.ICAO24 = icao24;
                adsbinfos.Add(icao24, info);
            }
            // keep receipt time for expiry
            info.LastSeen = DateTime.UtcNow;
            // add information
            if (velocity.HasValidVelocity)
                info.Speed = velocity.Velocity;
            if (velocity.HasValidHeading)
                info.Heading = velocity.Heading;
            if (velocity.HasGeoMinusBaro)
                info.GeoMinusBaro = velocity.GeoMinusBaro;
            else
                info.GeoMinusBaro = int.MinValue;

            Log("DecodeVelocityOverGroundMsg", "VelocityOverGroundMsg received", msg.RawMessage, info);
            return "[" + info.ICAO24 + "] VelocityOverGroundMsg: Speed=" + info.Speed.ToString() + ", Heading= " + info.Heading.ToString() + ", GeoMinusBaro=" + info.GeoMinusBaro.ToString(); ;
        }

        public string DecodeMessage(string raw_msg, DateTime timestamp)
        {
            // decode an ADS-B message and add information to list
            // cut off first and last character
            raw_msg = raw_msg.Substring(1, raw_msg.Length - 2);
            // do generic decoding first
            ModeSReply msg = LibADSB.Decoder.GenericDecoder(raw_msg);
            if (!msg.CheckParity)
            {
//                Log("DecodeMessage", "Parity error, no decode.", null);
                return ("Parity error, no decode.");
            }
            // parity is OK, let's start to sort the messages and calculate
            //                                        Console.WriteLine(msg.ToString());
            // lock adsbinfolist
            lock (adsbinfos)
          
            {
                try
                {
                    if (msg.GetType() == typeof(IdentificationMsg))
                    {
                        // Identification message;
                        return DecodeIdentificationMsg(msg, timestamp);
                    }
                    else if (msg.GetType() == typeof(AirbornePositionMsg))
                    {
                        // Airborne position message
                        return DecodeAirbornePositionMsg(msg, timestamp);
                    }
                    else if (msg.GetType() == typeof(VelocityOverGroundMsg))
                    {
                        // Velocity over ground message
                        return DecodeVelocityOverGroundMsg(msg, timestamp);
                    }
                    else if (msg.GetType() == typeof(AirspeedHeadingMsg))
                    {
                        // Airspeed heading message
                        return DecodeAirspeedHeadingMsg(msg, timestamp);
                    }
                }
                catch (Exception ex)
                {
                    string s = msg.GetType().ToString();
                    return "Error while decoding " + s + ": " + ex.Message;
                }
            }
//            Log("DecodeMessage", "Unknown message.", null);
            return ("Unknown message.");
        }

        public ArrayList GetPlanes()
        {
            // read watch file
            string filename = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "adsbwatch.txt");
            try
            {
                Watch.Clear();
                using (StreamReader sr = new StreamReader(filename))
                {
                    while (!sr.EndOfStream)
                    {
                        string line = sr.ReadLine();
                        Watch.Add(line);
                    }
                }
            }
            catch
            {

            }

            ArrayList list = new ArrayList();
            lock (adsbinfos)
            {
            // expire inactive aircraft (including incomplete aircraft and pending CPR messages)
            // using the elapsed receipt time and the TTL [min]
            DateTime now = DateTime.UtcNow;
            List<string> expired = new List<string>();
            foreach (KeyValuePair<string, ADSBInfo> info in adsbinfos)
            {
                // no negative ages on wall clock rollback
                if (info.Value.LastSeen > now)
                    info.Value.LastSeen = now;
                if ((now - info.Value.LastSeen).TotalMinutes > ttl)
                    expired.Add(info.Key);
            }
            foreach (string key in expired)
                adsbinfos.Remove(key);
            // return a list of ADSBInfos
            foreach (KeyValuePair<string, ADSBInfo> info in adsbinfos)
            {
                // check for positions not emitted so far
                // a position is offered once per revision, also when its metadata gets complete later
                if (info.Value.PosRevision > info.Value.SentPosRevision)
                {
                    // check if entry is complete
                    if ((!String.IsNullOrEmpty(info.Value.ICAO24)) &&
                        (!String.IsNullOrEmpty(info.Value.Call)) &&
                        // finite coordinates within the geographic domain
                        // (comparing with double.NaN by inequality is always true)
                        !double.IsNaN(info.Value.Lat) && !double.IsInfinity(info.Value.Lat) &&
                        (info.Value.Lat >= -90) && (info.Value.Lat <= 90) &&
                        !double.IsNaN(info.Value.Lon) && !double.IsInfinity(info.Value.Lon) &&
                        (info.Value.Lon >= -180) && (info.Value.Lon <= 180) &&
                        // barometric or direct geometric height
                        ((info.Value.BaroAlt != int.MinValue) || (info.Value.GeoAlt != int.MinValue)) &&
                        (info.Value.Speed != int.MinValue) &&
                        (info.Value.Heading != int.MinValue)
                        )
                    {
                        list.Add(info.Value);
                        // advance the watermark only after successful emission
                        info.Value.SentPosRevision = info.Value.PosRevision;
                    }
                }
            }
            }
            return list;
        }
    }
}
