// Written by media/drive/health/make.js: where the patches of the car lie on the health page.
namespace Drive.Core
{
    public static class HealthPictures
    {
        public static readonly string[] Name = { "fl", "rl", "left", "fr", "rr", "right", "boot", "bonnet", "boot_left", "boot_right" };
        public static readonly int[] X = { 98, 99, 98, 246, 244, 244, 156, 154, 156, 244 };
        public static readonly int[] Y = { 68, 110, 68, 68, 116, 68, 143, 28, 143, 143 };
        public static readonly int[] W = { 66, 67, 68, 56, 57, 58, 96, 92, 10, 8 };
        public static readonly int[] H = { 66, 61, 103, 66, 55, 103, 75, 38, 28, 28 };
    }
}
