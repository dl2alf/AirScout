// Formulas courtesy of http://www.movable-type.co.uk/scripts/latlong.html

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace ScoutBase.Core
{
    public class LatLon
    {

        public class Earth
        {
            public static double Radius = 6371;
        }

        public class GPoint : Object
        {
            public double Lat;
            public double Lon;

            public GPoint()
            {
                Lat = Double.NaN;
                Lon = Double.NaN;
            }

            public GPoint(double lat, double lon)
            {
                Lat = lat;
                Lon = lon;
            }
        }

        public class GRect : Object
        {
            public double MinLat;
            public double MinLon;
            public double MaxLat;
            public double MaxLon;

            public GRect()
            {
                MinLat = Double.NaN;
                MinLon = Double.NaN;
                MaxLat = Double.NaN;
                MaxLon = Double.NaN;
            }

            public GRect(double minlat, double minlon, double maxlat, double maxlon)
            {
                MinLat = minlat;
                MinLon = minlon;
                MaxLat = maxlat;
                MaxLon = maxlon;
            }
        }

        public class GPath : Object
        {
            public double Lat1;
            public double Lon1;
            public double Lat2;
            public double Lon2;

            public GPath()
            {
                Lat1 = Double.NaN;
                Lon1 = Double.NaN;
                Lat2 = Double.NaN;
                Lon2 = Double.NaN;
            }

            public GPath(double lat1, double lon1, double lat2, double lon2)
            {
                Lat1 = lat1;
                Lon1 = lon1;
                Lat2 = lat2;
                Lon2 = lon2;
            }
        }

        public static double Distance(string myloc, string loc)
        {
            return Distance(MaidenheadLocator.LatFromLoc(myloc), MaidenheadLocator.LonFromLoc(myloc), MaidenheadLocator.LatFromLoc(loc), MaidenheadLocator.LonFromLoc(loc));
        }

        public static double Distance(double mylat, double mylon, double lat, double lon)
        {
            double R = Earth.Radius;
            double dLat = (mylat - lat);
            double dLon = (mylon - lon);
            double a = Math.Sin(dLat / 180 * Math.PI / 2) * Math.Sin(dLat / 180 * Math.PI / 2) +
                    Math.Sin(dLon / 180 * Math.PI / 2) * Math.Sin(dLon / 180 * Math.PI / 2) * Math.Cos(mylat / 180 * Math.PI) * Math.Cos(lat / 180 * Math.PI);
            // protect against rounding near the antipode: a slightly above 1 would make sqrt(1 - a) NaN
            a = Math.Max(0, Math.Min(1, a));
            return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        public static double Bearing(string myloc, string loc)
        {
            return Bearing(MaidenheadLocator.LatFromLoc(myloc), MaidenheadLocator.LonFromLoc(myloc), MaidenheadLocator.LatFromLoc(loc), MaidenheadLocator.LonFromLoc(loc));
        }

        public static double Bearing(double mylat, double mylon, double lat, double lon)
        {
            double dLat = (lat - mylat);
            double dLon = (lon - mylon);
            double y = Math.Sin(dLon / 180 * Math.PI) * Math.Cos(lat / 180 * Math.PI);
            double x = Math.Cos(mylat / 180 * Math.PI) * Math.Sin(lat / 180 * Math.PI) - Math.Sin(mylat / 180 * Math.PI) * Math.Cos(lat / 180 * Math.PI) * Math.Cos(dLon / 180 * Math.PI);
            return (Math.Atan2(y, x) / Math.PI * 180 + 360) % 360;
        }

        /// <summary>
        /// Wraps a longitude that lies within one turn of the valid range into [-180, 180).
        /// Values already in range are returned unchanged.
        /// </summary>
        /// <param name="lon">The longitude [deg].</param>
        /// <returns>The longitude in [-180, 180) [deg].</returns>
        public static double WrapLongitude(double lon)
        {
            if (lon >= 180)
                return lon - 360;
            if (lon < -180)
                return lon + 360;
            return lon;
        }

        public static GPoint MidPoint(double mylat, double mylon, double lat, double lon)
        {
            // more accurate spherical midpoint
            double aslatdiff = (mylat - lat);
            double aslondiff = (mylon - lon);
            double bx = Math.Cos(lat / 180 * Math.PI) * Math.Cos(-aslondiff / 180 * Math.PI);
            double by = Math.Cos(lat / 180 * Math.PI) * Math.Sin(-aslondiff / 180 * Math.PI);
            double latm = Math.Atan2(Math.Sin(mylat / 180 * Math.PI) + Math.Sin(lat / 180 * Math.PI), Math.Sqrt((Math.Cos(mylat / 180 * Math.PI) + bx) * (Math.Cos(mylat / 180 * Math.PI) + bx) + by * by)) / Math.PI * 180;
            double lonm = mylon + Math.Atan2(by, Math.Cos(mylat / 180 * Math.PI) + bx) / Math.PI * 180;
            return new GPoint(latm, WrapLongitude(lonm));
        }

        public static GPoint DestinationPoint(double mylat, double mylon, double bearing, double distance)
        {
            double R = Earth.Radius;
            double lat = Math.Asin(Math.Sin(mylat / 180 * Math.PI) * Math.Cos(distance / R) + Math.Cos(mylat / 180 * Math.PI) * Math.Sin(distance / R) * Math.Cos(bearing / 180 * Math.PI));
            double lon = mylon / 180 * Math.PI + Math.Atan2(Math.Sin(bearing / 180 * Math.PI) * Math.Sin(distance / R) * Math.Cos(mylat / 180 * Math.PI), Math.Cos(distance / R) - Math.Sin(mylat / 180 * Math.PI) * Math.Sin(lat));
            return new GPoint(lat / Math.PI * 180, WrapLongitude(lon / Math.PI * 180));
        }

        // stable initial bearing components (east, north) for nearly collinear intersection inputs
        // use the latitude difference directly to avoid subtracting similar products
        private static void IntersectionBearing(double lat1, double lat2, double dlon, out double east, out double north)
        {
            double l = dlon / 180 * Math.PI;
            if (dlon % 180 == 0)
                east = 0;
            else
                east = Math.Cos(lat2 / 180 * Math.PI) * Math.Sin(l);
            north = Math.Sin((lat2 - lat1) / 180 * Math.PI) + 2 * Math.Sin(lat1 / 180 * Math.PI) * Math.Cos(lat2 / 180 * Math.PI) * Math.Sin(l / 2) * Math.Sin(l / 2);
            double norm = Math.Sqrt(east * east + north * north);
            east = east / norm;
            north = north / norm;
        }

        // sin and cos of a track bearing, exact for the four cardinal directions
        private static void TrackComponents(double bearing, out double sin, out double cos)
        {
            double b = bearing % 360;
            if (b < 0)
                b += 360;
            if (b == 0)
            {
                sin = 0;
                cos = 1;
            }
            else if (b == 90)
            {
                sin = 1;
                cos = 0;
            }
            else if (b == 180)
            {
                sin = 0;
                cos = -1;
            }
            else if (b == 270)
            {
                sin = -1;
                cos = 0;
            }
            else
            {
                sin = Math.Sin(bearing / 180 * Math.PI);
                cos = Math.Cos(bearing / 180 * Math.PI);
            }
        }

        // a sine of an angle between a track and the baseline that is (numerically) zero
        private static bool IntersectionCollinear(double sin, double sindist)
        {
            return (Math.Abs(sin) < 1e-12) || (Math.Abs(sin * sindist) < 1e-14);
        }

        private static double Clamp1(double x)
        {
            return Math.Max(-1, Math.Min(1, x));
        }

        public static GPoint IntersectionPoint(double mylat, double mylon, double mybearing, double lat, double lon, double bearing)
        {
            double dLat = (lat - mylat);
            double dLon = (lon - mylon);
            double brng13 = mybearing / 180 * Math.PI;
            double brng23 = bearing / 180 * Math.PI;
            double brng12 = 0;
            double brng21 = 0;
            // protect against rounding: clamp all asin/acos arguments to [-1, 1]
            double dist12 = 2 * Math.Asin(Clamp1(Math.Sqrt(Math.Sin(dLat / 2 / 180 * Math.PI) * Math.Sin(dLat / 2 / 180 * Math.PI) + Math.Cos(mylat / 180 * Math.PI) * Math.Cos(lat / 180 * Math.PI) * Math.Sin(dLon / 2 / 180 * Math.PI) * Math.Sin(dLon / 2 / 180 * Math.PI))));
            if (dist12 == 0) return null;
            double sindist = Math.Sin(dist12);

            // angles between the baseline and the two tracks from stable bearing components
            double e12, n12, e21, n21, s13, c13, s23, c23;
            IntersectionBearing(mylat, lat, dLon, out e12, out n12);
            IntersectionBearing(lat, mylat, -dLon, out e21, out n21);
            TrackComponents(mybearing, out s13, out c13);
            TrackComponents(bearing, out s23, out c23);
            double sin1 = s13 * n12 - c13 * e12;    // sin of angle 2-1-3
            double cos1 = c13 * n12 + s13 * e12;
            double sin2 = e21 * c23 - n21 * s23;    // sin of angle 1-2-3
            double cos2 = n21 * c23 + e21 * s23;
            bool collinear1 = IntersectionCollinear(sin1, sindist);
            bool collinear2 = IntersectionCollinear(sin2, sindist);
            // both tracks on the baseline great circle --> infinite intersections
            if (collinear1 && collinear2)
                return null;
            // point 2 lies on circle 1 --> it is the intersection
            if (collinear1)
                return new GPoint(lat, WrapLongitude(lon));
            // point 1 lies on circle 2 --> it is the intersection
            if (collinear2)
                return new GPoint(mylat, WrapLongitude(mylon));

            double dist13;
            // the acos-based bearings lose precision as their east components approach zero
            // use those components directly and factor the distance formula when either end of the baseline is close to a meridian
            if (Math.Min(Math.Abs(e12), Math.Abs(e21)) < 1e-3)
            {
                if (sin1 * sin2 < 0)
                    return null;       // ambiguous intersection
                // cancel sin(alpha1) from the spherical formula before evaluating it
                double sign = Math.Sign(sin1);
                dist13 = Math.Atan2(sign * sindist * sin2, sign * (sin1 * cos2 + cos1 * sin2 * Math.Cos(dist12)));
            }
            else
            {
                // initial/final bearings between points
                double brngA = Math.Acos(Clamp1((Math.Sin(lat / 180 * Math.PI) - Math.Sin(mylat / 180 * Math.PI) * Math.Cos(dist12)) / (Math.Sin(dist12) * Math.Cos(mylat / 180 * Math.PI))));
                double brngB = Math.Acos(Clamp1((Math.Sin(mylat / 180 * Math.PI) - Math.Sin(lat / 180 * Math.PI) * Math.Cos(dist12)) / (Math.Sin(dist12) * Math.Cos(lat / 180 * Math.PI))));
                if (Math.Sin(lon / 180 * Math.PI - mylon / 180 * Math.PI) > 0)
                {
                    brng12 = brngA;
                    brng21 = 2 * Math.PI - brngB;
                }
                else
                {
                    brng12 = 2 * Math.PI - brngA;
                    brng21 = brngB;
                }
                double alpha1 = (brng13 - brng12 + Math.PI) % (2 * Math.PI) - Math.PI;  // angle 2-1-3
                double alpha2 = (brng21 - brng23 + Math.PI) % (2 * Math.PI) - Math.PI;  // angle 1-2-3

                if ((Math.Sin(alpha1) == 0) && (Math.Sin(alpha2) == 0))
                    return null;  // infinite intersections
                if (Math.Sin(alpha1) * Math.Sin(alpha2) < 0)
                    return null;       // ambiguous intersection

                //alpha1 = Math.abs(alpha1);
                //alpha2 = Math.abs(alpha2);
                // ... Ed Williams takes abs of alpha1/alpha2, but seems to break calculation?

                double alpha3 = Math.Acos(Clamp1(-Math.Cos(alpha1) * Math.Cos(alpha2) + Math.Sin(alpha1) * Math.Sin(alpha2) * Math.Cos(dist12)));
                dist13 = Math.Atan2(Math.Sin(dist12) * Math.Sin(alpha1) * Math.Sin(alpha2), Math.Cos(alpha2) + Math.Cos(alpha1) * Math.Cos(alpha3));
            }
            double lat3 = Math.Asin(Clamp1(Math.Sin(mylat / 180 * Math.PI) * Math.Cos(dist13) + Math.Cos(mylat / 180 * Math.PI) * Math.Sin(dist13) * Math.Cos(brng13)));
            double dLon13 = Math.Atan2(Math.Sin(brng13) * Math.Sin(dist13) * Math.Cos(mylat / 180 * Math.PI), Math.Cos(dist13) - Math.Sin(mylat / 180 * Math.PI) * Math.Sin(lat3));
            double lon3 = mylon / 180 * Math.PI + dLon13;
            lon3 = (lon3 + 3 * Math.PI) % (2 * Math.PI) - Math.PI;  // normalise to -180..+180º

            return new GPoint(lat3 / Math.PI * 180, lon3 / Math.PI * 180);
        }

        /*
        public static double Lat(string loc)
        {
            double StepB1 = 10;
            double StepB2 = StepB1 / 10;
            double StepB3 = StepB2 / 24;
            double StartB1 = -90;
            double StartB2 = 0;
            double StartB3 = StepB3 / 2;
            try
            {
                loc = loc.ToUpper();
                if ((loc[1] < 'A') || (loc[1] > 'Z') ||
                    (loc[3] < '0') || (loc[3] > '9') ||
                    (loc[5] < 'A') || (loc[5] > 'X'))
                {
                    return -360;
                }
                return StartB1 + StepB1 * (System.Convert.ToInt16(loc[1]) - 0x41) +
                    StartB2 + StepB2 * (System.Convert.ToInt16(loc[3]) - 0x30) +
                    StartB3 + StepB3 * (System.Convert.ToInt16(loc[5]) - 0x41);
            }
            catch
            {
                // Fehler bei der Breitenberechnung
                return -360;
            }
        }

        public static double Lon(string loc)
        {
            try
            {
                double StepL1 = 20;
                double StepL2 = StepL1 / 10;
                double StepL3 = StepL2 / 24;
                double StartL1 = -180;
                double StartL2 = 0;
                double StartL3 = StepL3 / 2;
                loc = loc.ToUpper();
                if ((loc[0] < 'A') || (loc[0] > 'Z') ||
                    (loc[2] < '0') || (loc[2] > '9') ||
                    (loc[4] < 'A') || (loc[4] > 'X'))
                {
                    return -360;
                }
                return StartL1 + StepL1 * (System.Convert.ToInt16(loc[0]) - 0x41) +
                    StartL2 + StepL2 * (System.Convert.ToInt16(loc[2]) - 0x30) +
                    StartL3 + StepL3 * (System.Convert.ToInt16(loc[4]) - 0x41);
            }
            catch
            {
                // Fehler bei der Längenberechnung
                return -360;
            }
        }

        public static string Loc(double lat, double lon)
        {
            try
            {
                double StepB1 = 10;
                double StepB2 = StepB1 / 10;
                double StepB3 = StepB2 / 24;
                double StartB1 = -90;
                double StartB2 = 0;
                double StartB3 = StepB3 / 2;
                double StepL1 = 20;
                double StepL2 = StepL1 / 10;
                double StepL3 = StepL2 / 24;
                double StartL1 = -180;
                double StartL2 = 0;
                double StartL3 = StepL3 / 2;
                int i0, i1, i2, i3, i4, i5;
                char S0, S1, S2, S3, S4, S5;
                i0 = System.Convert.ToInt32(Math.Floor((lon - StartL1) / StepL1));
                S0 = System.Convert.ToChar(i0 + 0x41);
                lon = lon - i0 * StepL1 - StartL1;
                i2 = System.Convert.ToInt32(Math.Floor((lon - StartL2) / StepL2));
                S2 = System.Convert.ToChar(i2 + 0x30);
                lon = lon - i2 * StepL2 - StartL2;
                i4 = System.Convert.ToInt32((lon - StartL3) / StepL3);
                S4 = System.Convert.ToChar(i4 + 0x41);
                i1 = System.Convert.ToInt32(Math.Floor((lat - StartB1) / StepB1));
                S1 = System.Convert.ToChar(i1 + 0x41);
                lat = lat - i1 * StepB1 - StartB1;
                i3 = System.Convert.ToInt32(Math.Floor((lat - StartB2) / StepB2));
                S3 = System.Convert.ToChar(i3 + 0x30);
                lat = lat - i3 * StepB2 - StartB2;
                i5 = System.Convert.ToInt32((lat - StartB3) / StepB3);
                S5 = System.Convert.ToChar(i5 + 0x41);
                string S = System.String.Concat(S0, S1, S2, S3, S4, S5);
                return S;
            }
            catch
            {
                // Fehler bei der Locatorberechnung
                return "";
            }
        }

    */
        public static bool IsPrecise(string loc, double lat, double lon)
        {
            loc = loc.ToUpper();
            double mlat = MaidenheadLocator.LatFromLoc(loc);
            double mlon = MaidenheadLocator.LonFromLoc(loc);
            string mloc = MaidenheadLocator.LocFromLatLon(lat, lon,false,loc.Length);
            if ((loc == mloc) && ((Math.Abs(mlat - lat) > 0.00001) || (mlon - lon) > 0.00001))
            {
                return true;
            }
            return false;
        }


    }
}
