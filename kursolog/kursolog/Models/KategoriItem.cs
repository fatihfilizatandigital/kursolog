namespace kursolog.Models
{
    public class KategoriItem
    {
        public int Id { get; set; }
        public string Ad { get; set; }
        public int? UstKategoriId { get; set; }
        public int Sira { get; set; }
    }
}
