export interface User {
  id: number;
  username: string;
  email: string;
}

export interface LoginRequest {
  username: string;
  password: string;
}

export interface RegisterRequest {
  username: string;
  email: string;
  password: string;
  confirmPassword: string;
}

export interface AuthResponse {
  success: boolean;
  token: string;
  message: string;
  user?: User;
}

export interface AnalysisData {
  id: number;
  plaka: string;
  filoAdi: string;
  istasyonAdi: string;
  satisBaslangic: string;
  satisBitis: string;
  litre: number;
  tutar: number;
  yakıtTipi: string;
  analizTarihi: string;
}

export interface LitreAraligi {
  aralik: string;
  doldurumSayisi: number;
  yuzde: number;
}

export interface SupheliArac {
  plaka: string;
  filoAdi: string;
  toplamDoldurum: number;
  toplamLitre: number;
  ortalama: number;
  supheliDurumlar: string[];
}

export interface IstasyonAnalizi {
  istasyonAdi: string;
  doldurumSayisi: number;
  toplamLitre: number;
}

export interface AnalysisSummary {
  toplamKayit: number;
  gecerliKayit: number;
  toplam010LDoldurum: number;
  toplamYakitMiktari: number;
  ortalamaDoldurum: number;
  enKucukDoldurum: number;
  enBuyukDoldurum: number;
  islemYapilanAracSayisi: number;
  islemYapilanIstasyonSayisi: number;
  litreAraliklari: LitreAraligi[];
  supheliAraclar: SupheliArac[];
  istasyonAnalizleri: IstasyonAnalizi[];
} 