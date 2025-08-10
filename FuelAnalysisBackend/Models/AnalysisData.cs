namespace FuelAnalysisBackend.Models
{
    public class AnalysisData
    {
        public int Id { get; set; }
        public string Plaka { get; set; } = string.Empty;
        public string FiloAdi { get; set; } = string.Empty;
        public string IstasyonAdi { get; set; } = string.Empty;
        public DateTime SatisBaslangic { get; set; }
        public DateTime SatisBitis { get; set; }
        public decimal Litre { get; set; }
        public decimal Tutar { get; set; }
        public string YakıtTipi { get; set; } = string.Empty;
        public string AnalizTarihi { get; set; } = string.Empty;
    }

    public class AnalysisSummary
    {
        public int ToplamKayit { get; set; }
        public int GecerliKayit { get; set; }
        public int Toplam010LDoldurum { get; set; }
        public decimal ToplamYakitMiktari { get; set; }
        public decimal OrtalamaDoldurum { get; set; }
        public decimal EnKucukDoldurum { get; set; }
        public decimal EnBuyukDoldurum { get; set; }
        public int IslemYapilanAracSayisi { get; set; }
        public int IslemYapilanIstasyonSayisi { get; set; }
        public List<LitreAraligi> LitreAraliklari { get; set; } = new();
        public List<SupheliArac> SupheliAraclar { get; set; } = new();
        public List<IstasyonAnalizi> IstasyonAnalizleri { get; set; } = new();
    }

    public class LitreAraligi
    {
        public string Aralik { get; set; } = string.Empty;
        public int DoldurumSayisi { get; set; }
        public decimal Yuzde { get; set; }
    }

    public class SupheliArac
    {
        public string Plaka { get; set; } = string.Empty;
        public string FiloAdi { get; set; } = string.Empty;
        public int ToplamDoldurum { get; set; }
        public decimal ToplamLitre { get; set; }
        public decimal Ortalama { get; set; }
        public List<string> SupheliDurumlar { get; set; } = new();
    }

    public class IstasyonAnalizi
    {
        public string IstasyonAdi { get; set; } = string.Empty;
        public int DoldurumSayisi { get; set; }
        public decimal ToplamLitre { get; set; }
    }
} 