namespace OlympusDawn
{
    internal static class DawnPalette
    {
        internal static string Hex(Finish finish)
        {
            switch (finish)
            {
                case Finish.Ivory: return "F4E7CE";
                case Finish.Stone: return "DDC6A5";
                case Finish.Vein: return "9D907E";
                case Finish.Gold: return "F5B84B";
                case Finish.Bronze: return "AD6D32";
                case Finish.Night: return "182F49";
                case Finish.Lapis: return "1A6096";
                case Finish.Vermilion: return "BA3E39";
                case Finish.Tile: return "215470";
                case Finish.Basalt: return "515C73";
                case Finish.Cyan: return "55E6F4";
                case Finish.Sun: return "FFE8A5";
                case Finish.Pine: return "12454A";
                case Finish.Laurel: return "267365";
                case Finish.Seal: return "123756";
                case Finish.Sea: return "CEEBFA";
                default: return "FFFFFF";
            }
        }
    }
}
