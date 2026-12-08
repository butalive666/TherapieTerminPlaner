namespace TherapieTerminPlaner
{
    public class DistanceService
    {
        private const double EarthRadiusKm = 6371.0088;

        public double CalculateDistanceKm(double startLatitude, double startLongitude, double targetLatitude, double targetLongitude)
        {
            double dLat = ToRadians(targetLatitude - startLatitude);
            double dLon = ToRadians(targetLongitude - startLongitude);
            double lat1 = ToRadians(startLatitude);
            double lat2 = ToRadians(targetLatitude);

            double a =
                Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1) * Math.Cos(lat2) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

            double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

            return EarthRadiusKm * c;
        }

        private static double ToRadians(double degrees)
        {
            return degrees * Math.PI / 180;
        }
    }
}
