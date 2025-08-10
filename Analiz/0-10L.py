import pandas as pd
import numpy as np
from datetime import datetime, timedelta
import warnings
from openpyxl import Workbook
from openpyxl.styles import PatternFill
from openpyxl.utils.dataframe import dataframe_to_rows
import argparse
import os
warnings.filterwarnings('ignore')

def clean_numeric_string(value):
    """Sayısal string değerini temizler ve float'a çevirir"""
    if pd.isna(value) or value == '':
        return np.nan
    
    value_str = str(value).strip()
    
    # Binlik ayırıcıları kaldır (nokta)
    if value_str.count('.') > 1:
        # Son noktadan önceki noktaları kaldır (binlik ayırıcı)
        parts = value_str.split('.')
        if len(parts) > 2:
            # Son parça ondalık kısım, diğerleri binlik
            integer_part = ''.join(parts[:-1])
            decimal_part = parts[-1]
            value_str = f"{integer_part}.{decimal_part}"
    
    # Virgülü noktaya çevir
    value_str = value_str.replace(',', '.')
    
    try:
        return float(value_str)
    except ValueError:
        return np.nan

def analyze_time_based_suspicious(df_small, time_hours):
    """Belirli saat aralığında şüpheli doldurumları analiz eder"""
    suspicious_cases = []
    
    for plaka in df_small['Plaka '].unique():
        if pd.isna(plaka) or plaka == '':
            continue
            
        plaka_data = df_small[df_small['Plaka '] == plaka].sort_values('Satış Başlangıç')
        
        if len(plaka_data) >= 2:  # En az 2 doldurum varsa
            # Ardışık doldurumlar arasındaki süreyi hesapla
            time_diffs = []
            suspicious_periods = []
            
            for i in range(1, len(plaka_data)):
                time_diff = plaka_data.iloc[i]['Satış Başlangıç'] - plaka_data.iloc[i-1]['Satış Bitiş']
                time_diff_hours = time_diff.total_seconds() / 3600
                time_diffs.append(time_diff_hours)
                
                # Belirtilen saat aralığında şüpheli doldurum var mı?
                if time_diff_hours <= time_hours:
                    suspicious_periods.append({
                        'İlk Doldurum': plaka_data.iloc[i-1]['Satış Başlangıç'],
                        'İkinci Doldurum': plaka_data.iloc[i]['Satış Başlangıç'],
                        'Süre (Saat)': time_diff_hours,
                        'İlk Litre': plaka_data.iloc[i-1]['Litre'],
                        'İkinci Litre': plaka_data.iloc[i]['Litre'],
                        'Toplam Litre': plaka_data.iloc[i-1]['Litre'] + plaka_data.iloc[i]['Litre'],
                        'İlk İstasyon': plaka_data.iloc[i-1]['İstasyon Adı'],
                        'İkinci İstasyon': plaka_data.iloc[i]['İstasyon Adı']
                    })
            
            # Şüpheli dönemler varsa kaydet
            if suspicious_periods:
                suspicious_info = {
                    'Plaka': plaka,
                    'Toplam Doldurum': len(plaka_data),
                    'Toplam Litre': plaka_data['Litre'].sum(),
                    'Ortalama Litre': plaka_data['Litre'].mean(),
                    'İlk Tarih': plaka_data['Satış Başlangıç'].min(),
                    'Son Tarih': plaka_data['Satış Başlangıç'].max(),
                    'Şüpheli Dönem Sayısı': len(suspicious_periods),
                    'Filo Adı': plaka_data['Filo Adı'].iloc[0] if 'Filo Adı' in plaka_data.columns else 'Bilinmiyor',
                    'İstasyon Sayısı': plaka_data['İstasyon Adı'].nunique(),
                    'En Küçük Doldurum': plaka_data['Litre'].min(),
                    'En Büyük Doldurum': plaka_data['Litre'].max(),
                    'Şüpheli Dönemler': suspicious_periods
                }
                suspicious_cases.append(suspicious_info)
    
    return suspicious_cases

def analyze_all_time_intervals(df_small):
    """Tüm zaman aralıklarını analiz eder ve karşılaştırır"""
    print("\n" + "=" * 80)
    print("DETAYLI ZAMAN BAZLI ŞÜPHELİ DURUM ANALİZİ")
    print("=" * 80)
    
    time_analyses = {}
    time_intervals = [0.5, 1, 2, 4, 6, 8, 12, 24]  # 30 dakika, 1, 2, 4, 6, 8, 12, 24 saat
    
    for hours in time_intervals:
        print(f"\n{hours} Saat İçinde Birden Fazla Doldurum Yapan Araçlar:")
        print("-" * 70)
        
        suspicious_cases = analyze_time_based_suspicious(df_small, hours)
        time_analyses[f'{hours}_saat'] = suspicious_cases
        
        if suspicious_cases:
            print(f"Toplam {len(suspicious_cases)} araç tespit edildi.")
            for i, case in enumerate(suspicious_cases, 1):
                print(f"{i}. {case['Plaka']} - {case['Filo Adı']} - {case['Şüpheli Dönem Sayısı']} şüpheli dönem")
                
                # İlk 3 şüpheli dönemi göster
                for j, period in enumerate(case['Şüpheli Dönemler'][:3], 1):
                    print(f"   {j}. {period['İlk Doldurum'].strftime('%d.%m %H:%M')} - {period['İkinci Doldurum'].strftime('%d.%m %H:%M')} ({period['Süre (Saat)']:.2f}s)")
        else:
            print("Şüpheli durum tespit edilmedi.")
    
    # Karşılaştırmalı analiz
    print("\n" + "=" * 80)
    print("ZAMAN ARALIĞI KARŞILAŞTIRMASI")
    print("=" * 80)
    
    comparison_data = []
    for hours in time_intervals:
        count = len(time_analyses[f'{hours}_saat'])
        comparison_data.append({
            'Saat': hours,
            'Araç Sayısı': count,
            'Toplam Şüpheli Dönem': sum(len(case['Şüpheli Dönemler']) for case in time_analyses[f'{hours}_saat'])
        })
    
    comparison_df = pd.DataFrame(comparison_data)
    print(comparison_df.to_string(index=False))
    
    return time_analyses

def detect_suspicious_fills_for_coloring(df_small):
    """Gün içerisinde ard arda gelen aynı plakaları tespit eder ve renklendirme için hazırlar"""
    suspicious_fills = []
    
    # Tarih bazında grupla
    for tarih in df_small['Satış Başlangıç'].dt.date.unique():
        gun_data = df_small[df_small['Satış Başlangıç'].dt.date == tarih].sort_values('Satış Başlangıç')
        
        # Plaka bazında grupla
        for plaka in gun_data['Plaka '].unique():
            if pd.isna(plaka) or plaka == '':
                continue
                
            plaka_data = gun_data[gun_data['Plaka '] == plaka].sort_values('Satış Başlangıç')
            
            # Sadece aynı gün içinde birden fazla doldurum varsa, o günkü doldurumları şüpheli kabul et
            if len(plaka_data) >= 2:  # En az 2 doldurum varsa
                for idx, row in plaka_data.iterrows():
                    suspicious_fills.append({
                        'plaka': plaka,
                        'tarih': tarih,
                        'doldurum_index': idx,
                        'litre': row['Litre'],
                        'sebep': f'Aynı gün {len(plaka_data)} doldurum'
                    })
    
    return suspicious_fills

def apply_color_coding_to_excel(df_grouped, suspicious_fills, worksheet):
    """Excel'de gün içerisinde ard arda gelen aynı plakaları renklendirir"""
    from openpyxl.styles import PatternFill
    from datetime import datetime
    
    # Renk paleti (farklı tonlar)
    colors = [
        "FFB6C1",  # Açık pembe
        "FF69B4",  # Pembe
        "FF1493",  # Koyu pembe
        "FFC0CB",  # Açık pembe
        "FFB6C1",  # Açık pembe
        "FF69B4",  # Pembe
        "FF1493",  # Koyu pembe
        "FFC0CB",  # Açık pembe
    ]
    
    # Şüpheli doldurumları tarih-plaka bazında grupla
    suspicious_by_date_plaka = {}
    for fill in suspicious_fills:
        key = (fill['tarih'], fill['plaka'])
        if key not in suspicious_by_date_plaka:
            suspicious_by_date_plaka[key] = []
        suspicious_by_date_plaka[key].append(fill['doldurum_index'])
    
    # Renk ata
    plaka_colors = {}
    color_index = 0
    for (tarih, plaka) in suspicious_by_date_plaka.keys():
        if plaka not in plaka_colors:
            plaka_colors[plaka] = colors[color_index % len(colors)]
            color_index += 1
    
    colored_rows = 0
    # Plaka ve Satış Başlangıç sütunlarının index'ini bul
    plaka_col = None
    satis_baslangic_col = None
    
    for i, col_name in enumerate(df_grouped.columns):
        if 'Plaka' in col_name:
            plaka_col = i
        elif 'Satış Başlangıç' in col_name:
            satis_baslangic_col = i
    
    if plaka_col is None or satis_baslangic_col is None:
        print("Plaka veya Satış Başlangıç sütunu bulunamadı!")
        return
    
    print(f"\n--- DataFrame sütunları ---")
    for i, col in enumerate(df_grouped.columns):
        print(f"  {i}: {col}")
    print(f"---\n")
    
    print(f"--- Şüpheli anahtarlar (tarih, plaka) ---")
    for key in suspicious_by_date_plaka.keys():
        print(f"  {repr(key)}")
    print("---\n")
    
    for excel_row_idx, (idx, row) in enumerate(df_grouped.iterrows(), start=2):  # Excel'de 2. satırdan başlar
        plaka_value = str(row.iloc[plaka_col]).strip()
        tarih_date = None
        
        # Satış Başlangıç sütunundan tarih al
        satis_baslangic_value = row.iloc[satis_baslangic_col]
        
        if pd.notna(satis_baslangic_value):
            if isinstance(satis_baslangic_value, datetime):
                tarih_date = satis_baslangic_value.date()
            elif isinstance(satis_baslangic_value, str) and satis_baslangic_value.strip() != "":
                try:
                    # String formatından datetime'a çevir
                    tarih_date = datetime.strptime(satis_baslangic_value, '%d.%m.%Y %H:%M:%S').date()
                except:
                    pass
        
        if tarih_date is None or plaka_value == '' or plaka_value.lower() == 'nan':
            continue
        
        # Debug: Her satırda (tarih, plaka) ve şüpheli listede olup olmadığını yazdır
        is_suspicious = (tarih_date, plaka_value) in suspicious_by_date_plaka
        print(f"Satır {excel_row_idx}: Tarih: {tarih_date}, Plaka: {repr(plaka_value)} | Şüpheli: {is_suspicious}")
        
        # Eğer bu (tarih, plaka) şüpheli listede varsa satırı boya
        if is_suspicious:
            color = plaka_colors[plaka_value]
            for col in range(1, len(df_grouped.columns) + 1):
                cell = worksheet.cell(row=excel_row_idx, column=col)
                cell.fill = PatternFill(start_color=color, end_color=color, fill_type="solid")
            colored_rows += 1
            print(f"  -> Satır {excel_row_idx} boyandı!")
    
    print(f"\nToplam {len(suspicious_fills)} şüpheli doldurum {len(plaka_colors)} farklı plaka için renklendirildi.")
    print(f"Renklendirilen satır sayısı: {colored_rows}")
    print(f"Şüpheli plakalar: {list(plaka_colors.keys())}")
    for plaka in plaka_colors.keys():
        plaka_fills = [f for f in suspicious_fills if f['plaka'] == plaka]
        print(f"  {plaka}: {len(plaka_fills)} şüpheli doldurum")

def yakit_analiz(input_path: str | None = None, start_date_arg: str | None = None, end_date_arg: str | None = None, output_path: str | None = None):
    """
    0-10 litre arası yakıt doldurumlarını analiz eder
    1 Mayıs - 31 Temmuz 2025 tarihleri arasındaki verileri inceler
    """
    
    print("Yakıt Analiz Raporu Başlatılıyor...")
    print("=" * 50)
    
    # Veri dosyasını oku
    try:
        if input_path is None or str(input_path).strip() == "":
            # Geriye dönük uyumluluk için eski CSV yolunu dene
            default_csv = 'data/satis/istasyon-satis/mayis_haziran_temmuz_satis-raporu.csv'
            if os.path.exists(default_csv):
                input_path = default_csv
            else:
                raise FileNotFoundError("Giriş dosyası belirtilmedi ve varsayılan CSV bulunamadı")

        ext = os.path.splitext(input_path)[1].lower()
        if ext in ['.xlsx', '.xls']:
            df = pd.read_excel(input_path)
        else:
            df = pd.read_csv(input_path, encoding='utf-8', sep=';')

        print(f"Veri dosyası okundu: {input_path}. Toplam {len(df)} kayıt.")
    except Exception as e:
        print(f"Veri dosyası okunamadı: {e}")
        return
    
    # Başlıkları normalize et ve beklenen sütunları esnek eşle
    original_columns = list(df.columns)
    norm_map = {c: str(c).strip().lower().replace('\u00a0', ' ').replace('\xa0', ' ').strip() for c in original_columns}
    df.columns = [norm_map[c] for c in original_columns]

    def find_col(*candidates):
        for cand in candidates:
            cand_norm = cand.strip().lower()
            for col in df.columns:
                if col == cand_norm:
                    return col
        for cand in candidates:
            cand_norm = cand.strip().lower()
            for col in df.columns:
                if cand_norm in col:
                    return col
        return None

    col_start = find_col('satış başlangıç', 'satis baslangic', 'satis başlangıç', 'satıs baslangıc') or 'satış başlangıç'
    col_end = find_col('satış bitiş', 'satis bitis', 'satis bitiş', 'satıs bitıs') or 'satış bitiş'
    col_litre = find_col('litre') or 'litre'
    col_plaka = find_col('plaka', 'plaka ') or 'plaka '
    col_istasyon = find_col('istasyon adı', 'istasyon adi') or 'istasyon adı'
    col_filo = find_col('filo adı', 'filo adi') or 'filo adı'

    # Tarih sütunlarını datetime'a çevir
    df[col_start] = pd.to_datetime(df[col_start], errors='coerce')
    df[col_end] = pd.to_datetime(df[col_end], errors='coerce')
    
    # Litre sütununu sayısal değere çevir (Türkçe format: virgül ondalık ayırıcı)
    df[col_litre] = df[col_litre].apply(clean_numeric_string)
    
    # NaN değerleri filtrele
    df = df.dropna(subset=[col_litre])
    
    print(f"Litre değeri olan kayıt sayısı: {len(df)}")
    print(f"Litre aralığı: {df['Litre'].min():.2f} - {df['Litre'].max():.2f}")
    
    # Tarih aralığını filtrele (argüman varsa onu kullan)
    if start_date_arg and end_date_arg:
        try:
            start_date = datetime.strptime(start_date_arg, '%Y-%m-%d')
            end_date = datetime.strptime(end_date_arg, '%Y-%m-%d') + timedelta(hours=23, minutes=59, seconds=59)
        except Exception:
            # Şayet format tutmazsa mevcut sabitleri kullan
            start_date = datetime(2025, 5, 1)
            end_date = datetime(2025, 7, 31, 23, 59, 59)
    else:
        start_date = datetime(2025, 5, 1)
        end_date = datetime(2025, 7, 31, 23, 59, 59)
    
    df_filtered = df[(df[col_start] >= start_date) & 
                     (df[col_start] <= end_date)]
    
    print(f"Tarih aralığında {len(df_filtered)} kayıt bulundu.")
    
    # 0-10 litre arası doldurumları filtrele
    df_small = df_filtered[(df_filtered[col_litre] > 0) & (df_filtered[col_litre] <= 10)]

    # Analiz fonksiyonlarının beklediği sabit başlıklarla çalışan bir kopya oluştur
    df_small_std = df_small.copy()
    rename_map_all = {}
    if 'Satış Başlangıç' not in df_small_std.columns:
        rename_map_all[col_start] = 'Satış Başlangıç'
    if 'Satış Bitiş' not in df_small_std.columns:
        rename_map_all[col_end] = 'Satış Bitiş'
    if 'Litre' not in df_small_std.columns:
        rename_map_all[col_litre] = 'Litre'
    if col_plaka in df_small_std.columns and 'Plaka ' not in df_small_std.columns:
        rename_map_all[col_plaka] = 'Plaka '
    if col_istasyon in df_small_std.columns and 'İstasyon Adı' not in df_small_std.columns:
        rename_map_all[col_istasyon] = 'İstasyon Adı'
    if col_filo in df_small_std.columns and 'Filo Adı' not in df_small_std.columns:
        rename_map_all[col_filo] = 'Filo Adı'
    if rename_map_all:
        df_small_std = df_small_std.rename(columns=rename_map_all)
    
    print(f"\n0-10 litre arası doldurum sayısı: {len(df_small)}")
    
    if len(df_small) == 0:
        print("0-10 litre arası doldurum bulunamadı.")
        return
    
    # Günlük analiz
    print("\n" + "=" * 50)
    print("GÜNLÜK ANALİZ")
    print("=" * 50)
    
    df_small_std['Tarih'] = df_small_std['Satış Başlangıç'].dt.date
    daily_stats = df_small_std.groupby('Tarih').agg({
        'Litre': ['count', 'sum', 'mean'],
        'Plaka ': 'nunique'
    }).round(2)
    
    daily_stats.columns = ['Doldurum Sayısı', 'Toplam Litre', 'Ortalama Litre', 'Araç Sayısı']
    daily_stats = daily_stats.reset_index()
    
    print("Günlük 0-10L Doldurum İstatistikleri:")
    print(daily_stats.to_string(index=False))
    
    # Şüpheli durumları tespit et
    print("\n" + "=" * 50)
    print("ŞÜPHELİ DURUMLAR ANALİZİ")
    print("=" * 50)
    
    suspicious_cases = []
    
    # Plaka bazında analiz
    for plaka in df_small_std['Plaka '].unique():
        if pd.isna(plaka) or plaka == '':
            continue
            
        plaka_data = df_small_std[df_small_std['Plaka '] == plaka].sort_values('Satış Başlangıç')
        
        if len(plaka_data) >= 2:  # En az 2 doldurum varsa
            suspicious_reasons = []
            
            # 1. Ardışık doldurumlar arasındaki süreyi hesapla
            time_diffs = []
            for i in range(1, len(plaka_data)):
                time_diff = plaka_data.iloc[i]['Satış Başlangıç'] - plaka_data.iloc[i-1]['Satış Bitiş']
                time_diffs.append(time_diff.total_seconds() / 3600)  # Saat cinsinden
            
            # 1 saat içinde birden fazla doldurum varsa şüpheli
            if any(diff <= 1 for diff in time_diffs):
                suspicious_reasons.append('1 saat içinde birden fazla doldurum')
            
            # 2. Çok küçük miktarlar (1 litre altı)
            very_small_fills = plaka_data[plaka_data['Litre'] < 1]
            if len(very_small_fills) >= 2:
                suspicious_reasons.append(f'{len(very_small_fills)} adet 1L altı doldurum')
            
            # 3. Aynı gün içinde çok fazla doldurum
            daily_fills = plaka_data.groupby(plaka_data['Satış Başlangıç'].dt.date).size()
            if daily_fills.max() >= 3:
                suspicious_reasons.append(f'Aynı gün {daily_fills.max()} doldurum')
            
            # 4. Çok düşük ortalama doldurum miktarı
            avg_fill = plaka_data['Litre'].mean()
            if avg_fill < 2 and len(plaka_data) >= 3:
                suspicious_reasons.append(f'Çok düşük ortalama ({avg_fill:.2f}L)')
            
            # Şüpheli durum varsa kaydet
            if suspicious_reasons:
                suspicious_info = {
                    'Plaka': plaka,
                    'Toplam Doldurum': len(plaka_data),
                    'Toplam Litre': plaka_data['Litre'].sum(),
                    'Ortalama Litre': plaka_data['Litre'].mean(),
                    'İlk Tarih': plaka_data['Satış Başlangıç'].min(),
                    'Son Tarih': plaka_data['Satış Başlangıç'].max(),
                    'Şüpheli Durumlar': '; '.join(suspicious_reasons),
                    'Filo Adı': plaka_data['Filo Adı'].iloc[0] if 'Filo Adı' in plaka_data.columns else 'Bilinmiyor',
                    'İstasyon Sayısı': plaka_data['İstasyon Adı'].nunique(),
                    'En Küçük Doldurum': plaka_data['Litre'].min(),
                    'En Büyük Doldurum': plaka_data['Litre'].max()
                }
                suspicious_cases.append(suspicious_info)
    
    if suspicious_cases:
        print(f"Şüpheli durum tespit edilen araç sayısı: {len(suspicious_cases)}")
        print("\nŞüpheli Araçlar:")
        print("-" * 100)
        
        for i, case in enumerate(suspicious_cases, 1):
            print(f"{i}. Plaka: {case['Plaka']}")
            print(f"   Filo: {case['Filo Adı']}")
            print(f"   Toplam Doldurum: {case['Toplam Doldurum']}")
            print(f"   Toplam Litre: {case['Toplam Litre']:.2f}L")
            print(f"   Ortalama Litre: {case['Ortalama Litre']:.2f}L")
            print(f"   Tarih Aralığı: {case['İlk Tarih'].strftime('%d.%m.%Y')} - {case['Son Tarih'].strftime('%d.%m.%Y')}")
            print(f"   İstasyon Sayısı: {case['İstasyon Sayısı']}")
            print(f"   Litre Aralığı: {case['En Küçük Doldurum']:.2f}L - {case['En Büyük Doldurum']:.2f}L")
            print(f"   Şüpheli Durumlar: {case['Şüpheli Durumlar']}")
            print("-" * 100)
    else:
        print("Şüpheli durum tespit edilmedi.")
    
    # Detaylı zaman bazlı analiz
    # Zaman bazlı analiz için gerekli sabit başlıkları sağlayan kopya oluştur
    df_small_std = df_small.copy()
    rename_map = {}
    if 'Satış Başlangıç' not in df_small_std.columns:
        rename_map[col_start] = 'Satış Başlangıç'
    if 'Satış Bitiş' not in df_small_std.columns:
        rename_map[col_end] = 'Satış Bitiş'
    if 'Litre' not in df_small_std.columns:
        rename_map[col_litre] = 'Litre'
    if 'Plaka ' not in df_small_std.columns and col_plaka in df_small_std.columns:
        rename_map[col_plaka] = 'Plaka '
    if 'İstasyon Adı' not in df_small_std.columns and col_istasyon in df_small_std.columns:
        rename_map[col_istasyon] = 'İstasyon Adı'
    if rename_map:
        df_small_std = df_small_std.rename(columns=rename_map)
    time_analyses = analyze_all_time_intervals(df_small_std)
    
    # İstasyon bazında analiz
    print("\n" + "=" * 50)
    print("İSTASYON BAZINDA ANALİZ")
    print("=" * 50)
    
    if 'İstasyon Adı' in df_small_std.columns:
        station_stats = df_small_std.groupby('İstasyon Adı').agg({
            'Litre': ['count', 'sum', 'mean'],
            'Plaka ': 'nunique'
        }).round(2)
        station_stats.columns = ['Doldurum Sayısı', 'Toplam Litre', 'Ortalama Litre', 'Araç Sayısı']
        station_stats = station_stats.reset_index()
        station_stats = station_stats.sort_values('Doldurum Sayısı', ascending=False)
    else:
        station_stats = pd.DataFrame(columns=['İstasyon Adı','Doldurum Sayısı','Toplam Litre','Ortalama Litre','Araç Sayısı'])
    
    station_stats.columns = ['Doldurum Sayısı', 'Toplam Litre', 'Ortalama Litre', 'Araç Sayısı']
    station_stats = station_stats.reset_index()
    station_stats = station_stats.sort_values('Doldurum Sayısı', ascending=False)
    
    print("İstasyon Bazında 0-10L Doldurum İstatistikleri:")
    print(station_stats.to_string(index=False))
    
    # Excel raporu oluştur
    print("\n" + "=" * 50)
    print("EXCEL RAPORU OLUŞTURULUYOR")
    print("=" * 50)
    
    # Detaylı veri hazırlığı
    df_small_export = df_small_std.copy()
    
    # Gün içi sıralama ekle (o gün içinde kaçıncı doldurum)
    df_small_export['Gün İçi Sıra'] = df_small_export.groupby(df_small_export['Satış Başlangıç'].dt.date)['Satış Başlangıç'].rank(method='dense').astype(int)
    
    # Saat, dakika, saniye bilgilerini ayrı ayrı ekle
    df_small_export['Saat'] = df_small_export['Satış Başlangıç'].dt.hour
    df_small_export['Dakika'] = df_small_export['Satış Başlangıç'].dt.minute
    df_small_export['Saniye'] = df_small_export['Satış Başlangıç'].dt.second
    
    # Zaman formatını düzenle
    df_small_export['Satış Başlangıç'] = df_small_export['Satış Başlangıç'].dt.strftime('%d.%m.%Y %H:%M:%S')
    df_small_export['Satış Bitiş'] = df_small_export['Satış Bitiş'].dt.strftime('%d.%m.%Y %H:%M:%S')
    df_small_export['Tarih'] = df_small_export['Tarih'].astype(str)
    
    # Önce tarihe göre, sonra saate göre, sonra dakikaya göre, sonra saniyeye göre sırala
    df_small_export = df_small_export.sort_values(['Tarih', 'Saat', 'Dakika', 'Saniye'])
    
    # Tarih gruplandırması için yeni DataFrame oluştur
    grouped_data = []
    
    for tarih in df_small_export['Tarih'].unique():
        tarih_data = df_small_export[df_small_export['Tarih'] == tarih].copy()
        toplam_doldurum = len(tarih_data)
        
        # Her satır için tarih bilgisini düzenle
        for idx, row in tarih_data.iterrows():
            if row['Gün İçi Sıra'] == 1:  # İlk satırda tarih ve toplam sayı
                new_row = row.copy()
                new_row['Tarih'] = f"{tarih} (Toplam: {toplam_doldurum} doldurum)"
                grouped_data.append(new_row)
            else:  # Diğer satırlarda tarih boş
                new_row = row.copy()
                new_row['Tarih'] = ""
                grouped_data.append(new_row)
        
        # Tarih sonrası 3 satır boşluk ekle (son tarih hariç)
        if tarih != df_small_export['Tarih'].unique()[-1]:  # Son tarih değilse
            for _ in range(3):
                empty_row = pd.Series([""] * len(df_small_export.columns), index=df_small_export.columns)
                empty_row['Tarih'] = ""
                grouped_data.append(empty_row)
    
    # Yeni DataFrame oluştur
    df_grouped = pd.DataFrame(grouped_data)
    
    # Sütun sırasını düzenle
    columns_to_export = [
        'Tarih', 'Gün İçi Sıra', 'Saat', 'Dakika', 'Saniye',
        'Satış Başlangıç', 'Satış Bitiş', 'Plaka ', 'Litre', 
        'Tutar', 'İstasyon Adı', 'Filo Adı', 'Pompacı Adı'
    ]
    available_columns = [col for col in columns_to_export if col in df_grouped.columns]
    
    # Şüpheli doldurumları tespit et
    suspicious_fills = detect_suspicious_fills_for_coloring(df_small_std)
    
    # Excel dosyası oluştur
    # Çıktı dosya adı
    output_file = output_path if (output_path and str(output_path).strip() != "") else 'yakit_analiz_renkli.xlsx'

    with pd.ExcelWriter(output_file, engine='openpyxl') as writer:
        # Günlük analiz
        daily_stats.to_excel(writer, sheet_name='Günlük_Analiz', index=False)
        
        # İstasyon analizi
        station_stats.to_excel(writer, sheet_name='İstasyon_Analizi', index=False)
        
        # Şüpheli durumlar
        if suspicious_cases:
            suspicious_df = pd.DataFrame(suspicious_cases)
            suspicious_df['İlk Tarih'] = suspicious_df['İlk Tarih'].dt.strftime('%d.%m.%Y %H:%M')
            suspicious_df['Son Tarih'] = suspicious_df['Son Tarih'].dt.strftime('%d.%m.%Y %H:%M')
            suspicious_df.to_excel(writer, sheet_name='Şüpheli_Durumlar', index=False)
        
        # Zaman bazlı analizler
        for hours, cases in time_analyses.items():
            if cases:
                # Ana bilgiler
                main_data = []
                for case in cases:
                    main_data.append({
                        'Plaka': case['Plaka'],
                        'Filo Adı': case['Filo Adı'],
                        'Toplam Doldurum': case['Toplam Doldurum'],
                        'Toplam Litre': case['Toplam Litre'],
                        'Ortalama Litre': case['Ortalama Litre'],
                        'İlk Tarih': case['İlk Tarih'].strftime('%d.%m.%Y %H:%M'),
                        'Son Tarih': case['Son Tarih'].strftime('%d.%m.%Y %H:%M'),
                        'Şüpheli Dönem Sayısı': case['Şüpheli Dönem Sayısı'],
                        'İstasyon Sayısı': case['İstasyon Sayısı'],
                        'En Küçük Doldurum': case['En Küçük Doldurum'],
                        'En Büyük Doldurum': case['En Büyük Doldurum']
                    })
                
                main_df = pd.DataFrame(main_data)
                main_df.to_excel(writer, sheet_name=f'{hours}_Özet', index=False)
                
                # Detaylı şüpheli dönemler
                detail_data = []
                for case in cases:
                    for period in case['Şüpheli Dönemler']:
                        detail_data.append({
                            'Plaka': case['Plaka'],
                            'Filo Adı': case['Filo Adı'],
                            'İlk Doldurum Tarihi': period['İlk Doldurum'].strftime('%d.%m.%Y %H:%M'),
                            'İkinci Doldurum Tarihi': period['İkinci Doldurum'].strftime('%d.%m.%Y %H:%M'),
                            'Süre (Saat)': round(period['Süre (Saat)'], 2),
                            'İlk Doldurum (Litre)': period['İlk Litre'],
                            'İkinci Doldurum (Litre)': period['İkinci Litre'],
                            'Toplam Litre': period['Toplam Litre'],
                            'İlk İstasyon': period['İlk İstasyon'],
                            'İkinci İstasyon': period['İkinci İstasyon']
                        })
                
                if detail_data:
                    detail_df = pd.DataFrame(detail_data)
                    detail_df = detail_df.sort_values(['Plaka', 'İlk Doldurum Tarihi'])
                    detail_df.to_excel(writer, sheet_name=f'{hours}_Detay', index=False)
        
        # Detaylı veri (renklendirmeli)
        df_grouped[available_columns].to_excel(writer, sheet_name='Detaylı_Veri', index=False)
        
        # Renklendirme uygula
        workbook = writer.book
        worksheet = writer.sheets['Detaylı_Veri']
        apply_color_coding_to_excel(df_grouped, suspicious_fills, worksheet)
    
    print(f"Excel raporu '{output_file}' olarak kaydedildi.")
    
    # Özet istatistikler
    print("\n" + "=" * 50)
    print("ÖZET İSTATİSTİKLER")
    print("=" * 50)
    
    print(f"Toplam 0-10L doldurum sayısı: {len(df_small_std)}")
    print(f"Toplam yakıt miktarı: {df_small_std['Litre'].sum():.2f} litre")
    print(f"Ortalama doldurum miktarı: {df_small_std['Litre'].mean():.2f} litre")
    print(f"En küçük doldurum: {df_small_std['Litre'].min():.2f} litre")
    print(f"En büyük doldurum: {df_small_std['Litre'].max():.2f} litre")
    print(f"İşlem yapılan araç sayısı: {df_small_std['Plaka '].nunique()}")
    if 'İstasyon Adı' in df_small_std.columns:
        print(f"İşlem yapılan istasyon sayısı: {df_small_std['İstasyon Adı'].nunique()}")
    
    if suspicious_cases:
        print(f"Şüpheli durum tespit edilen araç sayısı: {len(suspicious_cases)}")
    
    # Zaman bazlı özet
    for hours in [0.5, 1, 2, 4, 6, 8, 12, 24]:
        if f'{hours}_saat' in time_analyses:
            count = len(time_analyses[f'{hours}_saat'])
            total_periods = sum(len(case['Şüpheli Dönemler']) for case in time_analyses[f'{hours}_saat'])
            print(f"{hours} saat içinde şüpheli doldurum yapan araç sayısı: {count} (toplam {total_periods} dönem)")
    
    # Litre aralıklarına göre dağılım
    print(f"\nLitre Aralıklarına Göre Dağılım:")
    litre_ranges = pd.cut(df_small['Litre'], bins=[0, 1, 2, 5, 10], labels=['0-1L', '1-2L', '2-5L', '5-10L'])
    range_counts = litre_ranges.value_counts().sort_index()
    for range_name, count in range_counts.items():
        print(f"  {range_name}: {count} doldurum")
    
    print("\nAnaliz tamamlandı!")

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description='0-10L Yakıt Analizi')
    parser.add_argument('--input', type=str, required=False, help='Giriş dosyası (xlsx/csv)')
    parser.add_argument('--start', type=str, required=False, help='Başlangıç tarihi (YYYY-MM-DD)')
    parser.add_argument('--end', type=str, required=False, help='Bitiş tarihi (YYYY-MM-DD)')
    parser.add_argument('--output', type=str, required=False, help='Çıktı Excel dosyası yolu')
    args = parser.parse_args()

    yakit_analiz(
        input_path=args.input,
        start_date_arg=args.start,
        end_date_arg=args.end,
        output_path=args.output
    )