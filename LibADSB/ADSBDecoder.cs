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
        // observation times of the single components
        public DateTime MotionTimestamp = DateTime.MinValue;
        public DateTime BaroAltTimestamp = DateTime.MinValue;
        public DateTime GeoAltTimestamp = DateTime.MinValue;
        public DateTime GeoMinusBaroTimestamp = DateTime.MinValue;

        public ADSBInfo()
        {
        }

        public ADSBInfo(ADSBInfo info)
        {
            // copy the reported values
            this.Timestamp = info.Timestamp;
            this.ICAO24 = info.ICAO24;
            this.Call = info.Call;
            this.Lat = info.Lat;
            this.Lon = info.Lon;
            this.BaroAlt = info.BaroAlt;
            this.GeoAlt = info.GeoAlt;
            this.GeoMinusBaro = info.GeoMinusBaro;
            this.Heading = info.Heading;
            this.Speed = info.Speed;
            this.LastPosTimestamp = info.LastPosTimestamp;
            this.NICSupplementA = info.NICSupplementA;
            this.NumPos = info.NumPos;
            this.LastSeen = info.LastSeen;
            this.MotionTimestamp = info.MotionTimestamp;
            this.BaroAltTimestamp = info.BaroAltTimestamp;
            this.GeoAltTimestamp = info.GeoAltTimestamp;
            this.GeoMinusBaroTimestamp = info.GeoMinusBaroTimestamp;
        }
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
            // store the latest valid position message for each parity, using the observation time of the message
            // an older message cannot replace a newer one of the same parity
            if (pos.IsOddFormat)
            {
                if ((info.LastOddAirborne == null) || (timestamp >= info.LastOddTimestamp))
                {
                    info.LastOddAirborne = pos;
                    info.LastOddTimestamp = timestamp;
                }
            }
            else
            {
                if ((info.LastEvenAirborne == null) || (timestamp >= info.LastEvenTimestamp))
                {
                    info.LastEvenAirborne = pos;
                    info.LastEvenTimestamp = timestamp;
                }
            }

            // prefer an admissible global pair: both parities, not more than 10s apart (inclusive, full precision)
            if ((info.LastEvenAirborne != null) && (info.LastOddAirborne != null) &&
                ((info.LastEvenTimestamp - info.LastOddTimestamp).Duration() <= new TimeSpan(0, 0, 10)))
            {
                // the newer message determines format and altitude, even message is preferred on equal timestamps
                bool oddisnewer = info.LastOddTimestamp > info.LastEvenTimestamp;
                AirbornePositionMsg newer = oddisnewer ? info.LastOddAirborne : info.LastEvenAirborne;
                AirbornePositionMsg older = oddisnewer ? info.LastEvenAirborne : info.LastOddAirborne;
                DateTime newertime = oddisnewer ? info.LastOddTimestamp : info.LastEvenTimestamp;
                // an older arrival cannot rewind the accepted position
                if ((info.LastPosTimestamp == DateTime.MinValue) || (newertime > info.LastPosTimestamp))
                {
                    try
                    {
                        double[] globalpos = newer.getGlobalPosition(older);
                        // we have a position --> store in info and update timestamp
                        AcceptPosition(info, globalpos, newer, newertime);
                        Log("DecodeAirbornePositionMsg", "Get global position, AirbornePositionMsg[TC" + newer.FormatTypeCode.ToString() + "]", msg.RawMessage, info);
                        return "[" + info.ICAO24 + "] AirbornePositionMsg[TC" + newer.FormatTypeCode.ToString() + "]: Lat= " + info.Lat.ToString("F8") + ", Lon=" + info.Lon.ToString("F8") + ", Alt= " + info.BaroAlt.ToString() + ", Time= " + info.Timestamp.ToString("HH:mm:ss.fff");
                    }
                    catch (Exception ex)
                    {
                        Log("DecodeAirbornePositionMsg", "Get global position, Exception[" + ex.Message + "]", msg.RawMessage, info);
                        info.NumPos = 0;
                    }
                }
                else
                {
                    Log("DecodeAirbornePositionMsg", "Global position is not newer than the accepted position.", msg.RawMessage, info);
                    return "[" + info.ICAO24 + "] AirbornePositionMsg: Position is not newer than the accepted position";
                }
            }

            // local CPR fallback relative to the last accepted position
            // only if the reference is not older than 10s and the reference cell is unambiguous for the possible motion
            if (!double.IsNaN(info.Lat) && !double.IsNaN(info.Lon) && (info.LastPosTimestamp != DateTime.MinValue))
            {
                double age = (timestamp - info.LastPosTimestamp).TotalSeconds;
                if ((age >= 0) && (age <= 10))
                {
                    try
                    {
                        // use local CPR
                        double[] localpos = pos.getLocalPosition(info.Lat, info.Lon);
                        if (IsLocalPositionAdmissible(pos, info.Lat, info.Lon, age, localpos))
                        {
                            // we have a pos --> store in info and update timestamp
                            AcceptPosition(info, localpos, pos, timestamp);
                            Log("DecodeAirbornePositionMsg", "Get local position, AirbornePositionMsg[TC" + pos.FormatTypeCode.ToString() + "]", msg.RawMessage, info);
                            return "[" + info.ICAO24 + "] AirbornePositionMsg[TC" + pos.FormatTypeCode.ToString() + "]: Lat= " + info.Lat.ToString("F8") + ", Lon=" + info.Lon.ToString("F8") + ", Alt= " + info.BaroAlt.ToString() + ", Time= " + info.Timestamp.ToString("HH:mm:ss.fff");
                        }
                    }
                    catch (Exception ex)
                    {
                        Log("DecodeAirbornePositionMsg", "Get local position, Exception[" + ex.Message + "]", msg.RawMessage, info);
                        info.NumPos = 0;
                    }
                }
            }

            // wait for global reacquisition
            Log("DecodeAirbornePositionMsg", "Valid position not calculated so far or outdated.", msg.RawMessage, info);
            info.NumPos = 0;
            return "[" + info.ICAO24 + "] AirbornePositionMsg: No decoding possible yet";
        }

        private void AcceptPosition(ADSBInfo info, double[] position, AirbornePositionMsg pos, DateTime timestamp)
        {
            // stores an accepted position and its observation time
            // the accepted position is the reference for local decoding, aged on the same clock as the incoming messages
            info.Lat = position[0];
            info.Lon = position[1];
            // store barometric and geometric height in separate slots with their observation time
            // the newest explicit unavailable observation clears the slot
            if (pos.IsBarometricAltitude)
            {
                if (timestamp >= info.BaroAltTimestamp)
                {
                    info.BaroAlt = pos.HasValidAltitude ? pos.Altitude : int.MinValue;
                    info.BaroAltTimestamp = timestamp;
                }
            }
            else
            {
                if (timestamp >= info.GeoAltTimestamp)
                {
                    info.GeoAlt = pos.HasValidAltitude ? pos.Altitude : int.MinValue;
                    info.GeoAltTimestamp = timestamp;
                }
            }
            info.LastPosTimestamp = timestamp;
            // timestamp the report with the observation time of the accepted position
            info.Timestamp = timestamp;
            info.PosRevision++;
            info.NumPos++;
        }

        private static double CPRMod(double a, double b)
        {
            return ((a % b) + b) % b;
        }

        private bool IsLocalPositionAdmissible(AirbornePositionMsg pos, double reflat, double reflon, double age, double[] candidate)
        {
            // local CPR decoding is only unambiguous if the possible motion since the reference position
            // stays inside half a CPR cell and inside one NL band
            // possible motion: 6000kts (rounded up maximum encoded ground speed sqrt(2) * (1023 - 1) * 4kts)
            if ((age < 0) || (age > 10))
                return false;
            double cap_km = 6000.0 * 1.852 * age / 3600.0;
            double delta = cap_km / 6371.0;
            double delta_deg = delta / Math.PI * 180.0;
            bool odd = pos.IsOddFormat;
            double Dlat = odd ? 360.0 / 59.0 : 360.0 / 60.0;
            // one CPR quantum for each fix (reference and candidate)
            double qlat = Dlat / 131072.0;
            double lathw = delta_deg + 2 * qlat;
            // envelope must not touch a pole
            if (Math.Abs(reflat) + lathw >= 90)
                return false;
            double sinratio = Math.Sin(delta) / Math.Cos(reflat / 180.0 * Math.PI);
            if (sinratio >= 1)
                return false;
            double lo = reflat - lathw;
            double hi = reflat + lathw;
            // expanded latitude interval must fit inside a single NL band
            double nl = pos.NL(lo);
            if (pos.NL(hi) != nl)
                return false;
            if ((lo < 0) && (hi > 0) && (pos.NL(0) != nl))
                return false;
            double Dlon = 360.0 / Math.Max(1.0, nl - (odd ? 1.0 : 0.0));
            double qlon = Dlon / 131072.0;
            double lonhw = Math.Asin(sinratio) / Math.PI * 180.0 + 2 * qlon;
            // both half widths strictly below half the cell widths
            if (!(lathw < Dlat / 2) || !(lonhw < Dlon / 2))
                return false;
            // candidate must lie within the displacement cap including quantization tolerance
            double dlat = (candidate[0] - reflat) / 180.0 * Math.PI;
            double dlon = (CPRMod(candidate[1] - reflon + 180.0, 360.0) - 180.0) / 180.0 * Math.PI;
            double a = Math.Sin(dlat / 2) * Math.Sin(dlat / 2) + Math.Cos(reflat / 180.0 * Math.PI) * Math.Cos(candidate[0] / 180.0 * Math.PI) * Math.Sin(dlon / 2) * Math.Sin(dlon / 2);
            double dist_km = 6371.0 * 2 * Math.Atan2(Math.Sqrt(Math.Min(1.0, a)), Math.Sqrt(Math.Max(0.0, 1 - a)));
            double tol_km = 2 * Math.Sqrt(qlat * qlat + Math.Pow(qlon * Math.Cos(reflat / 180.0 * Math.PI), 2)) / 180.0 * Math.PI * 6371.0;
            if (dist_km > cap_km + tol_km)
                return false;
            return true;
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
            // keep the newest observation only, an explicit unavailable observation clears the value
            if (timestamp >= info.GeoMinusBaroTimestamp)
            {
                if (heading.HasGeoMinusBaro)
                    info.GeoMinusBaro = heading.GeoMinusBaro;
                else
                    info.GeoMinusBaro = int.MinValue;
                info.GeoMinusBaroTimestamp = timestamp;
            }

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
            // keep the newest observation only, an explicit unavailable observation clears the ground motion
            if (timestamp >= info.MotionTimestamp)
            {
                if (velocity.HasValidVelocity)
                    info.Speed = velocity.Velocity;
                else
                    info.Speed = int.MinValue;
                if (velocity.HasValidHeading)
                    info.Heading = velocity.Heading;
                else
                    info.Heading = int.MinValue;
                info.MotionTimestamp = timestamp;
            }
            if (timestamp >= info.GeoMinusBaroTimestamp)
            {
                if (velocity.HasGeoMinusBaro)
                    info.GeoMinusBaro = velocity.GeoMinusBaro;
                else
                    info.GeoMinusBaro = int.MinValue;
                info.GeoMinusBaroTimestamp = timestamp;
            }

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

        private bool IsFresh(DateTime t, DateTime postime, DateTime now)
        {
            // a component is fresh if it is at or before the evaluation time,
            // not older than TTL at evaluation and not more than TTL apart from the position (inclusive)
            if (t == DateTime.MinValue)
                return false;
            if (t > now)
                return false;
            TimeSpan maxage = new TimeSpan(0, ttl, 0);
            if (now - t > maxage)
                return false;
            if ((t - postime).Duration() > maxage)
                return false;
            return true;
        }

        private ADSBInfo GetFreshInfo(ADSBInfo info, DateTime now)
        {
            // returns a copy which contains only fresh components, stale components are unavailable
            ADSBInfo fresh = new ADSBInfo(info);
            if (!IsFresh(info.MotionTimestamp, info.Timestamp, now))
            {
                fresh.Speed = int.MinValue;
                fresh.Heading = int.MinValue;
            }
            if (!IsFresh(info.BaroAltTimestamp, info.Timestamp, now))
                fresh.BaroAlt = int.MinValue;
            if (!IsFresh(info.GeoAltTimestamp, info.Timestamp, now))
                fresh.GeoAlt = int.MinValue;
            // correction must be fresh and within TTL of the pressure altitude it corrects
            if (!IsFresh(info.GeoMinusBaroTimestamp, info.Timestamp, now) ||
                (fresh.BaroAlt == int.MinValue) ||
                ((info.GeoMinusBaroTimestamp - info.BaroAltTimestamp).Duration() > new TimeSpan(0, ttl, 0)))
                fresh.GeoMinusBaro = int.MinValue;
            return fresh;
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
                    // use only fresh components (ground motion, heights and correction)
                    ADSBInfo fresh = GetFreshInfo(info.Value, now);
                    // check if entry is complete
                    if ((!String.IsNullOrEmpty(fresh.ICAO24)) &&
                        (!String.IsNullOrEmpty(fresh.Call)) &&
                        // finite coordinates within the geographic domain
                        // (comparing with double.NaN by inequality is always true)
                        !double.IsNaN(fresh.Lat) && !double.IsInfinity(fresh.Lat) &&
                        (fresh.Lat >= -90) && (fresh.Lat <= 90) &&
                        !double.IsNaN(fresh.Lon) && !double.IsInfinity(fresh.Lon) &&
                        (fresh.Lon >= -180) && (fresh.Lon <= 180) &&
                        // barometric or direct geometric height
                        ((fresh.BaroAlt != int.MinValue) || (fresh.GeoAlt != int.MinValue)) &&
                        (fresh.Speed != int.MinValue) &&
                        (fresh.Heading != int.MinValue)
                        )
                    {
                        list.Add(fresh);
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
