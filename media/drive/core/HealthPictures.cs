// Written by media/drive/health/make.js: where the patches of the car lie on the health page.
namespace Drive.Core
{
    public static class HealthPictures
    {
        public static readonly string[] Name = { "fl", "rl", "left", "fr", "rr", "right", "boot", "bonnet" };
        public static readonly int[] X = { 99, 104, 99, 230, 237, 230, 145, 156 };
        public static readonly int[] Y = { 71, 103, 71, 71, 103, 71, 153, 29 };
        public static readonly int[] W = { 71, 59, 71, 71, 59, 71, 110, 88 };
        public static readonly int[] H = { 75, 54, 86, 75, 54, 86, 64, 37 };
    }
}
