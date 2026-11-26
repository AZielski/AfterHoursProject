namespace Zaliczenie.Contracts;

public static class GeoMath
{
    private const double EarthRadiusM = 6_371_000;

    public static (double Lat, double Lon) Offset(
        double lat,
        double lon,
        double bearingDeg,
        double distanceM
    )
    {
        var angular = distanceM / EarthRadiusM;
        var bearing = ToRad(bearingDeg);
        var lat1 = ToRad(lat);
        var lon1 = ToRad(lon);

        var lat2 = Math.Asin(
            Math.Sin(lat1) * Math.Cos(angular)
                + Math.Cos(lat1) * Math.Sin(angular) * Math.Cos(bearing)
        );
        var lon2 =
            lon1
            + Math.Atan2(
                Math.Sin(bearing) * Math.Sin(angular) * Math.Cos(lat1),
                Math.Cos(angular) - Math.Sin(lat1) * Math.Sin(lat2)
            );
        return (ToDeg(lat2), ToDeg(lon2));
    }

    public static double DistanceM(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = ToRad(lat2 - lat1);
        var dLon = ToRad(lon2 - lon1);
        var a =
            Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
            + Math.Cos(ToRad(lat1))
                * Math.Cos(ToRad(lat2))
                * Math.Sin(dLon / 2)
                * Math.Sin(dLon / 2);
        return 2 * EarthRadiusM * Math.Asin(Math.Sqrt(a));
    }

    public static double BearingDeg(double lat1, double lon1, double lat2, double lon2)
    {
        var y = Math.Sin(ToRad(lon2 - lon1)) * Math.Cos(ToRad(lat2));
        var x =
            Math.Cos(ToRad(lat1)) * Math.Sin(ToRad(lat2))
            - Math.Sin(ToRad(lat1)) * Math.Cos(ToRad(lat2)) * Math.Cos(ToRad(lon2 - lon1));
        return (ToDeg(Math.Atan2(y, x)) + 360) % 360;
    }

    public static double AngleDifference(double a, double b)
    {
        var diff = Math.Abs(a - b) % 360;
        return diff > 180 ? 360 - diff : diff;
    }

    private static double ToRad(double deg) => deg * Math.PI / 180;

    private static double ToDeg(double rad) => rad * 180 / Math.PI;
}
