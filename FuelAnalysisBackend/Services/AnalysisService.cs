using Microsoft.EntityFrameworkCore;
using FuelAnalysisBackend.Data;
using FuelAnalysisBackend.Models;
using System.Globalization;
using OfficeOpenXml;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace FuelAnalysisBackend.Services
{
    public class AnalysisService : IAnalysisService
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebScrapingService _webScrapingService;
        private static bool _isAnalysisRunning = false;
        private static DateTime? _lastAnalysisTime = null;

        public AnalysisService(ApplicationDbContext context, IWebScrapingService webScrapingService)
        {
            _context = context;
            _webScrapingService = webScrapingService;
        }

        public async Task<(bool success, string message, string? outputFile, string? error)> Run010LAnalysisAsync(DateTime startDate, DateTime endDate)
        {
            try
            {
                // 1) Önce scraping ile dosyayı indir
                var scrapingResult = await _webScrapingService.ScrapeFiloSatisDataAsync(startDate, endDate);
                if (!scrapingResult.success || string.IsNullOrWhiteSpace(scrapingResult.data))
                {
                    return (false, scrapingResult.message, null, scrapingResult.message);
                }

                // 2) İndirilen dosyanın tam yolunu oluştur
                var currentDir = Directory.GetCurrentDirectory();
                var scrapedDir = Path.Combine(currentDir, "Data", "ScrapedFiles");
                var inputFileName = scrapingResult.data.Replace(".crdownload", ".xlsx");
                var inputFilePath = Path.Combine(scrapedDir, inputFileName);

                if (!File.Exists(inputFilePath))
                {
                    // .csv veya .xls kontrolü
                    var altCsv = Path.ChangeExtension(inputFilePath, ".csv");
                    var altXls = Path.ChangeExtension(inputFilePath, ".xls");
                    if (File.Exists(altCsv)) inputFilePath = altCsv;
                    else if (File.Exists(altXls)) inputFilePath = altXls;
                    else return (false, $"İndirilen dosya bulunamadı: {inputFilePath}", null, "Dosya yok");
                }

                // 3) Python script'ini çalıştır
                var pythonCandidates = new List<string>
                {
                    Path.Combine(Directory.GetCurrentDirectory(), "..", "Analiz", "0-10L.py"),
                    Path.Combine(Directory.GetCurrentDirectory(), "Analiz", "0-10L.py"),
                    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "Analiz", "0-10L.py")
                };

                var pythonScriptPath = pythonCandidates.FirstOrDefault(File.Exists) ?? string.Empty;
                if (string.IsNullOrEmpty(pythonScriptPath))
                {
                    return (false, "Python script bulunamadı", null, string.Join(" | ", pythonCandidates));
                }

                // Çıktı dosya adı (kullanıcı isteğine uygun ve unique)
                var startTag = startDate.ToString("ddMMyyyy");
                var endTag = endDate.ToString("ddMMyyyy");
                var outputFileName = $"0-10Lanaliz{startTag}-{endTag}.xlsx";
                var outputFilePath = Path.Combine(scrapedDir, outputFileName);

                // Python çalıştırma: birden fazla olası python yürütücüsünü sırayla dene
                var pythonExecutables = new List<string> { "py", "python", "python3" };
                int exitCode = -1;
                string lastStdErr = string.Empty;
                foreach (var pyexe in pythonExecutables)
                {
                    var startInfo = new ProcessStartInfo
                {
                    FileName = pyexe,
                    Arguments = $"\"{pythonScriptPath}\" --input \"{inputFilePath}\" --start {startDate:yyyy-MM-dd} --end {endDate:yyyy-MM-dd} --output \"{outputFilePath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = Path.GetDirectoryName(pythonScriptPath) ?? Directory.GetCurrentDirectory()
                };

                var outputBuilder = new StringBuilder();
                var errorBuilder = new StringBuilder();

                    try
                    {
                        using var process = new Process { StartInfo = startInfo };
                        process.OutputDataReceived += (sender, e) => { if (e.Data != null) outputBuilder.AppendLine(e.Data); };
                        process.ErrorDataReceived += (sender, e) => { if (e.Data != null) errorBuilder.AppendLine(e.Data); };
                        process.Start();
                        process.BeginOutputReadLine();
                        process.BeginErrorReadLine();
                        await process.WaitForExitAsync();
                        exitCode = process.ExitCode;
                        lastStdErr = errorBuilder.ToString();
                        if (exitCode == 0) break;
                    }
                    catch (Exception ex)
                    {
                        lastStdErr = ex.Message;
                    }
                }

                if (exitCode != 0 || !File.Exists(outputFilePath))
                {
                    // Python başarısız olduysa C# ile basit 0-10L filtresi uygulayarak çıktı üretmeyi dene
                    var fallbackOk = await TryGenerate010LWithCSharpAsync(inputFilePath, outputFilePath);
                    if (!fallbackOk)
                    {
                        return (false, "Python analizi hata ile bitti", null, lastStdErr);
                    }
                }

                return (true, "0-10L analizi tamamlandı", outputFileName, null);
            }
            catch (Exception ex)
            {
                return (false, "0-10L analizi sırasında hata oluştu", null, ex.Message);
            }
        }

        public async Task<(bool success, string message, string? outputFile, string? error)> RunMukerrerReportAsync(DateTime startDate, DateTime endDate)
        {
            try
            {
                // 1) Mükerrer rapor dosyasını indir
                var scrapingResult = await _webScrapingService.ScrapeMukerrerReportAsync(startDate, endDate);
                if (!scrapingResult.success || string.IsNullOrWhiteSpace(scrapingResult.data))
                {
                    return (false, scrapingResult.message, null, scrapingResult.message);
                }

                // 2) İndirilen dosyanın tam yolunu oluştur
                var currentDir = Directory.GetCurrentDirectory();
                var scrapedDir = Path.Combine(currentDir, "Data", "ScrapedFiles");
                var inputFileName = scrapingResult.data.Replace(".crdownload", ".xlsx");
                var inputFilePath = Path.Combine(scrapedDir, inputFileName);

                if (!File.Exists(inputFilePath))
                {
                    // .csv veya .xls kontrolü
                    var altCsv = Path.ChangeExtension(inputFilePath, ".csv");
                    var altXls = Path.ChangeExtension(inputFilePath, ".xls");
                    if (File.Exists(altCsv)) inputFilePath = altCsv;
                    else if (File.Exists(altXls)) inputFilePath = altXls;
                    else return (false, $"İndirilen dosya bulunamadı: {inputFilePath}", null, "Dosya yok");
                }

                // 3) Çıktı dosya adı
                var startTag = startDate.ToString("ddMMyyyy");
                var endTag = endDate.ToString("ddMMyyyy");
                var outputFileName = $"mukerrer_{startTag}-{endTag}.xlsx";
                var outputFilePath = Path.Combine(scrapedDir, outputFileName);

                // Şimdilik Python yok; doğrudan kopyala/normalize: EPPlus ile açıp Detaylı_Veri olarak yaz
                var ok = await TryNormalizeMukerrerAsync(inputFilePath, outputFilePath);
                if (!ok)
                {
                    // basit kopya fallback
                    try { File.Copy(inputFilePath, outputFilePath, true); }
                    catch { return (false, "Mükerrer dosyası işlenemedi", null, "Normalize failed"); }
                }

                return (true, "Mükerrer raporu hazırlandı", outputFileName, null);
            }
            catch (Exception ex)
            {
                return (false, "Mükerrer raporu hazırlanırken hata oluştu", null, ex.Message);
            }
        }

        public async Task<(bool success, string message, string? outputFile, string? error)> RunAracSatisReportAsync(DateTime startDate, DateTime endDate)
        {
            try
            {
                var scrapingResult = await _webScrapingService.ScrapeAracSatisReportAsync(startDate, endDate);
                if (!scrapingResult.success || string.IsNullOrWhiteSpace(scrapingResult.data))
                    return (false, scrapingResult.message, null, scrapingResult.message);

                var currentDir = Directory.GetCurrentDirectory();
                var scrapedDir = Path.Combine(currentDir, "Data", "ScrapedFiles");
                var inputFileName = scrapingResult.data.Replace(".crdownload", ".xlsx");
                var inputFilePath = Path.Combine(scrapedDir, inputFileName);
                if (!File.Exists(inputFilePath)) return (false, "Araç satış dosyası bulunamadı", null, "Dosya yok");

                // Çıktı: arac_satis_analiz_YYYYMMDD-YYYYMMDD.xlsx
                var outputFileName = $"arac_satis_analiz_{startDate:yyyyMMdd}-{endDate:yyyyMMdd}.xlsx";
                var outputFilePath = Path.Combine(scrapedDir, outputFileName);

                var ok = await TryBuildAracSatisIntervalAnalysisAsync(inputFilePath, outputFilePath);
                if (!ok) return (false, "Araç satış analiz dosyası üretilemedi", null, "Analiz başarısız");

                return (true, "Araç satış analiz hazır", outputFileName, null);
            }
            catch (Exception ex)
            {
                return (false, "Araç satış analizi sırasında hata", null, ex.Message);
            }
        }

        private static async Task<bool> TryBuildAracSatisIntervalAnalysisAsync(string inputFilePath, string outputFilePath)
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using var pkg = new ExcelPackage(new FileInfo(inputFilePath));
                // Tank raporlarında genelde tek sayfa var; ama varsa adı içinden seç
                var ws = pkg.Workbook.Worksheets.FirstOrDefault(s => (s.Name ?? "").ToLower().Contains("tank"))
                         ?? pkg.Workbook.Worksheets.FirstOrDefault();
                if (ws == null || ws.Dimension == null) return false;

                // Başlık satırını bul
                int rows = ws.Dimension.Rows, cols = ws.Dimension.Columns;
                int headerRow = 1;
                for (int r = 1; r <= Math.Min(50, rows); r++)
                {
                    int hits = 0;
                    for (int c = 1; c <= cols; c++)
                    {
                        var t = ws.Cells[r, c].Text?.Trim() ?? string.Empty;
                        if (t.Contains("Plaka", StringComparison.OrdinalIgnoreCase)) hits++;
                        if (t.Contains("Litre", StringComparison.OrdinalIgnoreCase)) hits++;
                    }
                    if (hits >= 2) { headerRow = r; break; }
                }

                int findCol(params string[] cands)
                {
                    for (int c = 1; c <= cols; c++)
                    {
                        var h = ws.Cells[headerRow, c].Text?.Trim() ?? string.Empty;
                        foreach (var cand in cands) if (h.IndexOf(cand, StringComparison.OrdinalIgnoreCase) >= 0) return c;
                    }
                    return -1;
                }

                int colTarih = findCol("Tarih");
                int colSaat = findCol("Saat");
                int colPlaka = findCol("Plaka");

                // Plaka ve zamanlara göre ardışık farkı hesapla
                var list = new List<(string Plaka, DateTime Zaman)>();
                for (int r = headerRow + 1; r <= rows; r++)
                {
                    var p = colPlaka == -1 ? "" : ws.Cells[r, colPlaka].Text?.Trim() ?? "";
                    var t = colTarih == -1 ? "" : ws.Cells[r, colTarih].Text?.Trim() ?? "";
                    var s = colSaat == -1 ? "00:00:00" : ws.Cells[r, colSaat].Text?.Trim() ?? "00:00:00";
                    if (string.IsNullOrWhiteSpace(p) || string.IsNullOrWhiteSpace(t)) continue;
                    if (!DateTime.TryParseExact(t + " " + s, new []{"dd.MM.yyyy HH:mm:ss","dd.MM.yyyy HH:mm","d.M.yyyy HH:mm:ss","d.M.yyyy HH:mm"}, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out var dt))
                        continue;
                    list.Add((p, dt));
                }

                var result = list.GroupBy(x => x.Plaka)
                                  .SelectMany(g => g.OrderBy(x => x.Zaman)
                                                    .Zip(g.OrderBy(x => x.Zaman).Skip(1), (a, b) => new { Plaka = g.Key, Ilk = a.Zaman, Sonraki = b.Zaman, Fark = b.Zaman - a.Zaman }))
                                  .ToList();

                using var outPkg = new ExcelPackage();
                var outWs = outPkg.Workbook.Worksheets.Add("AracSatis_Analiz");
                var headers = new[] { "Tarih", "Plaka", "Satış Sayısı", "Filo Adı", "Kit ID", "Litre", "Tutar", "Ortalama Litre", "1-2", "2-3", "3-4", "4-5", "5-6", "6-7", "7-8", "8-9", "9-10" };
                for (int i = 0; i < headers.Length; i++) outWs.Cells[1, i + 1].Value = headers[i];

                int row = 2;
                foreach (var rec in result)
                {
                    // farkı saat aralıklarına yerleştir
                    string span = rec.Fark.ToString("hh\\:mm\\:ss");
                    int colOffset = 9; // 1-2 sütunu
                    int putIndex = -1;
                    if (rec.Fark.TotalHours > 1 && rec.Fark.TotalHours <= 2) putIndex = 0;
                    else if (rec.Fark.TotalHours <= 3) putIndex = 1;
                    else if (rec.Fark.TotalHours <= 4) putIndex = 2;
                    else if (rec.Fark.TotalHours <= 5) putIndex = 3;
                    else if (rec.Fark.TotalHours <= 6) putIndex = 4;
                    else if (rec.Fark.TotalHours <= 7) putIndex = 5;
                    else if (rec.Fark.TotalHours <= 8) putIndex = 6;
                    else if (rec.Fark.TotalHours <= 9) putIndex = 7;
                    else if (rec.Fark.TotalHours <= 10) putIndex = 8;

                    // Tarih alanına grubun ilk tarihini yaz
                    outWs.Cells[row, 1].Value = rec.Ilk.ToString("dd.MM.yyyy");
                    outWs.Cells[row, 2].Value = rec.Plaka;
                    // Diğer bilgileri bilmiyoruz; boş geçiyoruz, sadece aralık sütununu dolduruyoruz
                    if (putIndex >= 0) outWs.Cells[row, colOffset + putIndex].Value = span;
                    row++;
                }

                outWs.Cells.AutoFitColumns();
                await outPkg.SaveAsAsync(new FileInfo(outputFilePath));
                return File.Exists(outputFilePath);
            }
            catch
            {
                return false;
            }
        }

        public async Task<(bool success, string message, string? outputFile, string? error)> RunMukerrerAracSatisCombinedAsync(DateTime startDate, DateTime endDate)
        {
            try
            {
                // Yalnızca İstasyon Satış raporunu indir; tek browser açılacak
                var istScrape = await _webScrapingService.ScrapeIstasyonSatisReportAsync(startDate, endDate);
                if (!istScrape.success || string.IsNullOrWhiteSpace(istScrape.data))
                    return (false, "İstasyon Satış raporu indirilemedi", null, istScrape.message);

                var currentDir = Directory.GetCurrentDirectory();
                var scrapedDir = Path.Combine(currentDir, "Data", "ScrapedFiles");
                var outFile = Path.Combine(scrapedDir, $"combined_{startDate:yyyyMMdd}-{endDate:yyyyMMdd}.xlsx");

                var ok = await TryBuildCombinedFromIstasyonAsync(
                    Path.Combine(scrapedDir, istScrape.data.Replace(".crdownload", ".xlsx")),
                    outFile);
                if (!ok) return (false, "Kombine analiz oluşturulamadı", null, "combine failed");
                return (true, "İstasyon Satış analiz dosyası hazır", Path.GetFileName(outFile), null);
            }
            catch (Exception ex)
            {
                return (false, "Kombine analiz sırasında hata", null, ex.Message);
            }
        }

        public async Task<(bool success, string message, string? outputFile, string? error)> RunLitreRangeAnalysisAsync(DateTime startDate, DateTime endDate, decimal minLitre, decimal maxLitre)
        {
            try
            {
                // İstasyon Satış raporunu indir
                var istScrape = await _webScrapingService.ScrapeIstasyonSatisReportAsync(startDate, endDate);
                if (!istScrape.success || string.IsNullOrWhiteSpace(istScrape.data))
                    return (false, "İstasyon Satış raporu indirilemedi", null, istScrape.message);

                var currentDir = Directory.GetCurrentDirectory();
                var scrapedDir = Path.Combine(currentDir, "Data", "ScrapedFiles");
                var inputPath = Path.Combine(scrapedDir, istScrape.data.Replace(".crdownload", ".xlsx"));
                if (!File.Exists(inputPath))
                {
                    var altCsv = Path.ChangeExtension(inputPath, ".csv");
                    var altXls = Path.ChangeExtension(inputPath, ".xls");
                    if (File.Exists(altCsv)) inputPath = altCsv; else if (File.Exists(altXls)) inputPath = altXls; else return (false, "İndirilen dosya bulunamadı", null, inputPath);
                }

                var outputFileName = $"litre_analiz_{minLitre:0.##}-{maxLitre:0.##}L_{startDate:yyyyMMdd}-{endDate:yyyyMMdd}.xlsx";
                var outputPath = Path.Combine(scrapedDir, outputFileName);

                var ok = await TryBuildLitreRangeFromIstasyonAsync(inputPath, outputPath, minLitre, maxLitre);
                if (!ok) return (false, "Litre aralığı analiz oluşturulamadı", null, "build failed");
                return (true, "Litre aralığı analiz hazır", outputFileName, null);
            }
            catch (Exception ex)
            {
                return (false, "Litre aralığı analizi hata", null, ex.Message);
            }
        }

        private static async Task<bool> TryBuildLitreRangeFromIstasyonAsync(string istasyonSatisFilePath, string outputFilePath, decimal minLitre, decimal maxLitre)
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                // 1) Kaynağı oku
                var records = new List<(DateTime? Date, DateTime? SortDate, string DateStr, string SatisBaslangic, string SatisBitis, string Plaka, string KitId, decimal Litre, decimal Tutar, string IstasyonAdi, string FiloAdi)>();
                using (var pkg = new ExcelPackage(new FileInfo(istasyonSatisFilePath)))
                {
                    var ws = pkg.Workbook.Worksheets.FirstOrDefault() ?? pkg.Workbook.Worksheets.First();
                    if (ws == null || ws.Dimension == null) return false;
                    int rows = ws.Dimension.Rows, cols = ws.Dimension.Columns;

                    // başlık satırını bulmak için ilk 50 satır taranır
                    int headerRow = 1;
                    for (int r = 1; r <= Math.Min(50, rows); r++)
                    {
                        int hits = 0;
                        for (int c = 1; c <= cols; c++)
                        {
                            var t = ws.Cells[r, c].Text?.Trim() ?? string.Empty;
                            if (t.IndexOf("Plaka", StringComparison.OrdinalIgnoreCase) >= 0) hits++;
                            if (t.IndexOf("Litre", StringComparison.OrdinalIgnoreCase) >= 0 || t.IndexOf("Miktar", StringComparison.OrdinalIgnoreCase) >= 0) hits++;
                        }
                        if (hits >= 2) { headerRow = r; break; }
                    }

                    int findCol(params string[] cands)
                    {
                        for (int c = 1; c <= cols; c++)
                        {
                            var h = ws.Cells[headerRow, c].Text?.Trim() ?? string.Empty;
                            foreach (var cand in cands) if (h.IndexOf(cand, StringComparison.OrdinalIgnoreCase) >= 0) return c;
                        }
                        return -1;
                    }

                    int colPlaka = findCol("Plaka");
                    int colTarih = findCol("Tarih");
                    int colSaat = findCol("Saat");
                    int colSatisBas = findCol("Satış Başlangıç", "Satis Baslangic");
                    int colSatisBit = findCol("Satış Bitiş", "Satis Bitis");
                    int colLitre = findCol("Litre", "Miktar");
                    int colTutar = findCol("Tutar");
                    int colIstasyon = findCol("İstasyon Adı", "Istasyon Adi", "Istasyon");
                    int colFilo = findCol("Filo Adı", "Filo Adi", "Filo");
                    int colKitId = findCol("Kit ID", "KitID", "Kit No", "KitNo", "Cihaz ID", "CihazID");

                    for (int r = headerRow + 1; r <= rows; r++)
                    {
                        try
                        {
                            var litText = colLitre == -1 ? "" : (ws.Cells[r, colLitre].Text?.Trim() ?? "");
                            if (string.IsNullOrWhiteSpace(litText)) continue;
                            if (!decimal.TryParse(litText.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var litre))
                                continue;
                            if (litre < minLitre || litre > maxLitre) continue;

                            string tarih = colTarih > 0 ? (ws.Cells[r, colTarih].Text?.Trim() ?? "") : "";
                            if (!string.IsNullOrEmpty(tarih) && tarih.Contains("(Toplam:")) tarih = tarih.Split('(')[0].Trim();
                            string satisBas = colSatisBas > 0 ? (ws.Cells[r, colSatisBas].Text?.Trim() ?? "") : "";
                            string satisBit = colSatisBit > 0 ? (ws.Cells[r, colSatisBit].Text?.Trim() ?? "") : "";
                            string plaka = colPlaka > 0 ? (ws.Cells[r, colPlaka].Text?.Trim() ?? "") : "";
                            string istasyonAdi = colIstasyon > 0 ? (ws.Cells[r, colIstasyon].Text?.Trim() ?? "") : "";
                            string filoAdi = colFilo > 0 ? (ws.Cells[r, colFilo].Text?.Trim() ?? "") : "";
                            string kitId = colKitId > 0 ? (ws.Cells[r, colKitId].Text?.Trim() ?? "") : "";
                            decimal tutar = 0m; if (colTutar > 0) decimal.TryParse((ws.Cells[r, colTutar].Text ?? "").Replace("₺"," ").Replace("TL"," ").Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out tutar);

                            DateTime? dateOnly = null; DateTime? sortDate = null;
                            if (DateTime.TryParse(tarih, out var dt)) { dateOnly = dt.Date; }
                            if (DateTime.TryParse(satisBas, out var sb)) sortDate = sb; else if (dateOnly.HasValue) sortDate = dateOnly.Value;
                            var dateStr = dateOnly.HasValue ? dateOnly.Value.ToString("dd.MM.yyyy") : tarih;

                            records.Add((dateOnly, sortDate, dateStr, satisBas, satisBit, plaka, kitId, litre, tutar, istasyonAdi, filoAdi));
                        }
                        catch { continue; }
                    }
                }

                // 2) Çıkış dosyası
                using var outPkg = new ExcelPackage();
                var groupWs = outPkg.Workbook.Worksheets.Add("Litre_Grup");
                var headers1 = new[] { "Tarih", "Satış Başlangıç", "Satış Bitiş", "Plaka", "Kit ID", "Litre", "Tutar", "İstasyon Adı", "Filo Adı" };
                for (int i = 0; i < headers1.Length; i++) groupWs.Cells[1, i + 1].Value = headers1[i];
                using (var range = groupWs.Cells[1,1,1,headers1.Length]) { range.Style.Font.Bold = true; }

                int row = 2;
                foreach (var grp in records.OrderBy(x => x.SortDate ?? DateTime.MaxValue).GroupBy(x => x.DateStr))
                {
                    int start = row;
                    foreach (var rec in grp)
                    {
                        groupWs.Cells[row, 2].Value = rec.SatisBaslangic;
                        groupWs.Cells[row, 3].Value = rec.SatisBitis;
                        groupWs.Cells[row, 4].Value = rec.Plaka;
                        groupWs.Cells[row, 5].Value = rec.KitId;
                        groupWs.Cells[row, 6].Value = rec.Litre;
                        groupWs.Cells[row, 7].Value = rec.Tutar;
                        groupWs.Cells[row, 8].Value = rec.IstasyonAdi;
                        groupWs.Cells[row, 9].Value = rec.FiloAdi;
                        row++;
                    }
                    if (row > start)
                    {
                        groupWs.Cells[start, 1, row - 1, 1].Merge = true;
                        groupWs.Cells[start, 1].Value = $"{grp.Key} (Toplam: {grp.Count()} satır)";
                        groupWs.Cells[start, 1].Style.Font.Bold = true;
                        row += 2; // boşluk
                    }
                }
                groupWs.Cells.AutoFitColumns();

                var detailWs = outPkg.Workbook.Worksheets.Add("Detaylı_Veri");
                var headers2 = new[] { "Satış Başlangıç", "Satış Bitiş", "Plaka", "Kit ID", "Litre", "Tutar", "İstasyon Adı", "Filo Adı" };
                for (int i = 0; i < headers2.Length; i++) detailWs.Cells[1, i + 1].Value = headers2[i];
                using (var range = detailWs.Cells[1,1,1,headers2.Length]) { range.Style.Font.Bold = true; }
                int drow = 2;
                foreach (var rec in records)
                {
                    detailWs.Cells[drow, 1].Value = rec.SatisBaslangic;
                    detailWs.Cells[drow, 2].Value = rec.SatisBitis;
                    detailWs.Cells[drow, 3].Value = rec.Plaka;
                    detailWs.Cells[drow, 4].Value = rec.KitId;
                    detailWs.Cells[drow, 5].Value = rec.Litre;
                    detailWs.Cells[drow, 6].Value = rec.Tutar;
                    detailWs.Cells[drow, 7].Value = rec.IstasyonAdi;
                    detailWs.Cells[drow, 8].Value = rec.FiloAdi;
                    drow++;
                }
                detailWs.Cells.AutoFitColumns();

                outPkg.Workbook.View.ActiveTab = 0;
                await outPkg.SaveAsAsync(new FileInfo(outputFilePath));
                return File.Exists(outputFilePath);
            }
            catch
            {
                return false;
            }
        }

        public async Task<(bool success, string message, string error, List<object> data)> GetLatestLitreRangeDataAsync(string? preferredFileName = null)
        {
            try
            {
                var scrapedDir = Path.Combine(Directory.GetCurrentDirectory(), "Data", "ScrapedFiles");
                string? excelPath = null;

                if (!string.IsNullOrWhiteSpace(preferredFileName))
                {
                    var candidate = Path.Combine(scrapedDir, preferredFileName);
                    if (File.Exists(candidate)) excelPath = candidate;
                }
                if (excelPath == null && Directory.Exists(scrapedDir))
                {
                    var latest = Directory.GetFiles(scrapedDir, "litre_analiz_*.xlsx").OrderByDescending(f => File.GetLastWriteTime(f)).FirstOrDefault();
                    if (!string.IsNullOrEmpty(latest)) excelPath = latest;
                }
                if (string.IsNullOrEmpty(excelPath) || !File.Exists(excelPath))
                    return (false, "Litre analiz Excel dosyası bulunamadı", "Dosya mevcut değil", new List<object>());

                var excelData = new List<object>();
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (var package = new ExcelPackage(new FileInfo(excelPath)))
                {
                    // Önce grup sayfasını dene; yoksa Detaylı_Veri'den gruplanmış çıktı üret
                    var worksheet = package.Workbook.Worksheets["Litre_Grup"]
                                   ?? package.Workbook.Worksheets["Detaylı_Veri"]
                                   ?? package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null || worksheet.Dimension == null)
                        return (false, "Excel sayfası okunamadı", "Worksheet yok", new List<object>());

                    int rows = worksheet.Dimension.Rows;
                    int cols = worksheet.Dimension.Columns;

                    // Başlık seti: Çıkış daima bu başlıklarla verilecek
                    var outHeaders = new[] { "Tarih", "Satış Başlangıç", "Satış Bitiş", "Plaka", "Kit ID", "Litre", "Tutar", "İstasyon Adı", "Filo Adı" };

                    // Kaynak başlıkları oku ve indeksle
                    string Normalize(string s)
                    {
                        s = (s ?? string.Empty).Trim().ToLowerInvariant();
                        s = s.Replace("ç","c").Replace("ğ","g").Replace("ı","i").Replace("ö","o").Replace("ş","s").Replace("ü","u");
                        var sb = new StringBuilder();
                        foreach (var ch in s) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                        return sb.ToString();
                    }

                    var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (int c = 1; c <= cols; c++)
                    {
                        var h = worksheet.Cells[1, c].Text?.Trim() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(h)) continue;
                        var norm = Normalize(h);
                        if (!headerMap.ContainsKey(norm)) headerMap[norm] = c;
                    }
                    int Find(params string[] keys)
                    {
                        foreach (var k in keys)
                        {
                            var nk = Normalize(k);
                            if (headerMap.TryGetValue(nk, out var idx)) return idx;
                            foreach (var kv in headerMap) if (kv.Key.Contains(nk)) return kv.Value;
                        }
                        return -1;
                    }

                    // Olası kolonlar
                    int colTarih = Find("Tarih");
                    int colSatisBas = Find("Satış Başlangıç", "Satis Baslangic");
                    int colSatisBit = Find("Satış Bitiş", "Satis Bitis");
                    int colPlaka = Find("Plaka");
                    int colLitre = Find("Litre", "Miktar");
                    int colTutar = Find("Tutar");
                    int colIstasyon = Find("İstasyon Adı", "Istasyon Adi", "Istasyon");
                    int colFilo = Find("Filo Adı", "Filo Adi", "Filo");
                    int colKit = Find("Kit ID", "KitID", "Kit No", "KitNo", "Cihaz ID", "CihazID");

                    var temp = new List<(DateTime? SortDate, string DateStr, string SatisBas, string SatisBit, string Plaka, string Kit, string Litre, string Tutar, string Istasyon, string Filo)>();

                    for (int r = 2; r <= rows; r++)
                    {
                        // Satır boşsa atla
                        bool any = false;
                        for (int c = 1; c <= cols; c++) { if (!string.IsNullOrWhiteSpace(worksheet.Cells[r, c].Text)) { any = true; break; } }
                        if (!any) continue;

                        string satisBas = colSatisBas > 0 ? (worksheet.Cells[r, colSatisBas].Text?.Trim() ?? "") : "";
                        string satisBit = colSatisBit > 0 ? (worksheet.Cells[r, colSatisBit].Text?.Trim() ?? "") : "";
                        string plaka = colPlaka > 0 ? (worksheet.Cells[r, colPlaka].Text?.Trim() ?? "") : "";
                        string litre = colLitre > 0 ? (worksheet.Cells[r, colLitre].Text?.Trim() ?? "") : "";
                        string tutar = colTutar > 0 ? (worksheet.Cells[r, colTutar].Text?.Trim() ?? "") : "";
                        string istasyon = colIstasyon > 0 ? (worksheet.Cells[r, colIstasyon].Text?.Trim() ?? "") : "";
                        string filo = colFilo > 0 ? (worksheet.Cells[r, colFilo].Text?.Trim() ?? "") : "";
                        string kit = colKit > 0 ? (worksheet.Cells[r, colKit].Text?.Trim() ?? "") : "";

                        string dateStr = colTarih > 0 ? (worksheet.Cells[r, colTarih].Text?.Trim() ?? "") : "";
                        if (!string.IsNullOrWhiteSpace(dateStr) && dateStr.Contains("(Toplam:")) dateStr = dateStr.Split('(')[0].Trim();
                        DateTime? sortDate = null;
                        if (string.IsNullOrWhiteSpace(dateStr))
                        {
                            if (DateTime.TryParse(satisBas, out var sb)) { sortDate = sb; dateStr = sb.ToString("dd.MM.yyyy"); }
                        }
                        else
                        {
                            if (DateTime.TryParse(dateStr, out var dtOnly)) sortDate = dtOnly;
                        }

                        temp.Add((sortDate, dateStr, satisBas, satisBit, plaka, kit, litre, tutar, istasyon, filo));
                    }

                    // Tarihe göre grupla ve ilk satıra etiket koy
                    foreach (var grp in temp
                        .Where(x => !string.IsNullOrWhiteSpace(x.DateStr))
                        .OrderBy(x => x.SortDate ?? DateTime.MaxValue)
                        .GroupBy(x => x.DateStr))
                    {
                        bool first = true;
                        int count = grp.Count();
                        foreach (var rec in grp)
                        {
                            var rowObj = new Dictionary<string, object?>
                            {
                                [outHeaders[0]] = first ? $"{grp.Key} (Toplam: {count} satır)" : "",
                                [outHeaders[1]] = rec.SatisBas,
                                [outHeaders[2]] = rec.SatisBit,
                                [outHeaders[3]] = rec.Plaka,
                                [outHeaders[4]] = rec.Kit,
                                [outHeaders[5]] = rec.Litre,
                                [outHeaders[6]] = rec.Tutar,
                                [outHeaders[7]] = rec.Istasyon,
                                [outHeaders[8]] = rec.Filo
                            };
                            excelData.Add(rowObj);
                            first = false;
                        }
                    }
                }
                return (true, "Excel verisi okundu", "", excelData);
            }
            catch (Exception ex)
            {
                return (false, "Litre analiz Excel okunurken hata", ex.Message, new List<object>());
            }
        }

        private static async Task<bool> TryBuildCombinedFromIstasyonAsync(string istasyonSatisFilePath, string outputFilePath)
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                // 1) İstasyon satış dosyasını oku ve kayıtları çıkar
                var records = new List<(DateTime Date, DateTime DateTime, string Plaka, string KitId, string FiloAdi, decimal Litre, decimal Tutar)>();
                using (var apkg = new ExcelPackage(new FileInfo(istasyonSatisFilePath)))
                {
                    // Zaman ve plaka içeren sheet'i bul (bazı dosyalarda rapor adı değişebiliyor)
                    var ws = apkg.Workbook.Worksheets.FirstOrDefault(s =>
                        (s.Dimension?.Rows ?? 0) > 1 &&
                        Enumerable.Range(1, s.Dimension?.Columns ?? 1)
                            .Select(c => (s.Cells[1,c].Text ?? string.Empty).ToLowerInvariant())
                            .Any(h => h.Contains("plaka"))
                    ) ?? apkg.Workbook.Worksheets.FirstOrDefault();
                    if (ws == null || ws.Dimension == null) return false;
                    int rows = ws.Dimension.Rows, cols = ws.Dimension.Columns;
                    // Gerçek başlık satırını bul ("Plaka" ve tarih/saat içeren bir başlık arar)
                    int headerRow = 1;
                    for (int r = 1; r <= Math.Min(rows, 50); r++)
                    {
                        bool hasPlaka = false, anyDate = false;
                        for (int c = 1; c <= cols; c++)
                        {
                            var h = (ws.Cells[r,c].Text ?? string.Empty).Trim();
                            if (string.IsNullOrEmpty(h)) continue;
                            if (h.IndexOf("Plaka", StringComparison.OrdinalIgnoreCase) >= 0) hasPlaka = true;
                            if (h.IndexOf("Tarih", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                h.IndexOf("Saat", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                h.IndexOf("Başlangıç", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                h.IndexOf("Baslangic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                h.IndexOf("Bitiş", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                h.IndexOf("Bitis", StringComparison.OrdinalIgnoreCase) >= 0)
                                anyDate = true;
                        }
                        if (hasPlaka && anyDate) { headerRow = r; break; }
                    }
                    // Baslikları al
                    var headers = new string[cols];
                    for (int c = 1; c <= cols; c++) headers[c-1] = ws.Cells[headerRow,c].Text?.Trim() ?? $"Kolon{c}";

                    int findCol(params string[] cands)
                    {
                        for (int c = 1; c <= cols; c++)
                        {
                            var h = headers[c-1];
                            foreach (var cand in cands) if (h.IndexOf(cand, StringComparison.OrdinalIgnoreCase) >= 0) return c;
                        }
                        return -1;
                    }

                    int colPlaka = findCol("Plaka");
                    int colTarih = findCol("Tarih");
                    int colSaat = findCol("Saat", "Saat Bilgisi");
                    int colSatisBaslangic = findCol("Satış Başlangıç", "Satis Baslangic", "Başlangıç", "Baslangic", "Başlangıç Zamanı", "Baslangic Zamani");
                    int colSatisBitis = findCol("Satış Bitiş", "Satis Bitis", "Bitiş", "Bitis", "Bitiş Zamanı", "Bitis Zamani");
                    int colKitId = findCol("Kit ID", "KitID", "Kit No", "KitNo", "Cihaz ID", "CihazID");
                    int colFilo = findCol("Filo Adı", "Filo Adi", "Filo");
                    int colLitre = findCol("Litre", "Miktar");
                    int colTutar = findCol("Tutar");
                    int colDakika = findCol("Dakika");
                    int colSaniye = findCol("Saniye");

                    for (int r = headerRow+1; r <= rows; r++)
                    {
                        string plate = colPlaka == -1 ? "" : ws.Cells[r,colPlaka].Text?.Trim() ?? "";
                        string kit = colKitId == -1 ? "" : ws.Cells[r,colKitId].Text?.Trim() ?? "";
                        if (string.IsNullOrWhiteSpace(plate)) continue;
                        string dateStr = colTarih == -1 ? string.Empty : ws.Cells[r,colTarih].Text?.Trim() ?? string.Empty;
                        string timeStr = colSaat == -1 ? string.Empty : ws.Cells[r,colSaat].Text?.Trim() ?? string.Empty;
                        DateTime dt = DateTime.MinValue;
                        bool dtValid = false;
                        // Tarih+Saat türetmeye çalış
                        // Önce Tarih+Saat tek sütundan okunabiliyorsa onu dene
                        bool okDateTime = (!string.IsNullOrEmpty(dateStr) && !string.IsNullOrEmpty(timeStr)) && DateTime.TryParseExact($"{dateStr} {timeStr}",
                            new []{"dd.MM.yyyy HH:mm:ss","dd.MM.yyyy HH:mm","d.M.yyyy HH:mm:ss","d.M.yyyy HH:mm"},
                            System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out dt);
                        dtValid = okDateTime;
                        // Saat/Dakika/Saniye ayrı ise birleştir
                        if (!dtValid && !string.IsNullOrEmpty(dateStr) && (colSaat > -1 || colDakika > -1 || colSaniye > -1))
                        {
                            string hh = colSaat == -1 ? "0" : (ws.Cells[r,colSaat].Text?.Trim() ?? "0");
                            string mm = colDakika == -1 ? "0" : (ws.Cells[r,colDakika].Text?.Trim() ?? "0");
                            string ss = colSaniye == -1 ? "0" : (ws.Cells[r,colSaniye].Text?.Trim() ?? "0");
                            // zero-pad
                            if (hh.Length == 1) hh = "0" + hh;
                            if (mm.Length == 1) mm = "0" + mm;
                            if (ss.Length == 1) ss = "0" + ss;
                            string composed = $"{dateStr} {hh}:{mm}:{ss}";
                            if (DateTime.TryParseExact(composed, new []{"dd.MM.yyyy HH:mm:ss","d.M.yyyy HH:mm:ss"}, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out dt))
                            {
                                dtValid = true;
                            }
                        }
                        if (!okDateTime)
                        {
                            // Satış başlangıç/bitiş alanlarından birini dene
                            string sb = colSatisBaslangic == -1 ? "" : ws.Cells[r,colSatisBaslangic].Text?.Trim() ?? "";
                            if (DateTime.TryParse(sb, out dt) || DateTime.TryParseExact(sb, new[]{"dd.MM.yyyy HH:mm:ss","dd.MM.yyyy HH:mm"}, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out dt))
                            {
                                dateStr = dt.ToString("dd.MM.yyyy");
                                dtValid = true;
                            }
                            else
                            {
                                string se = colSatisBitis == -1 ? "" : ws.Cells[r,colSatisBitis].Text?.Trim() ?? "";
                                if (DateTime.TryParse(se, out dt) || DateTime.TryParseExact(se, new[]{"dd.MM.yyyy HH:mm:ss","dd.MM.yyyy HH:mm"}, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out dt))
                                {
                                    dateStr = dt.ToString("dd.MM.yyyy");
                                    dtValid = true;
                                }
                                else
                                {
                                    // Satırda datetime içeren herhangi bir hücre var mı dene
                                    bool foundAny = false;
                                    for (int c = 1; c <= cols; c++)
                                    {
                                        var raw = ws.Cells[r,c].Text?.Trim();
                                        if (string.IsNullOrEmpty(raw)) continue;
                                        if (DateTime.TryParse(raw, out dt)) { dateStr = dt.ToString("dd.MM.yyyy"); foundAny = true; dtValid = true; break; }
                                        if (DateTime.TryParseExact(raw, new[]{"dd.MM.yyyy HH:mm:ss","dd.MM.yyyy HH:mm","dd.MM.yyyy","d.M.yyyy"}, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out dt))
                                        { dateStr = dt.ToString("dd.MM.yyyy"); foundAny = true; dtValid = true; break; }
                                    }
                                    if (!foundAny) continue; // zaman parse edilemedi
                                }
                            }
                        }
                        if (!dtValid) continue;
                        string filo = colFilo == -1 ? string.Empty : ws.Cells[r,colFilo].Text?.Trim() ?? string.Empty;
                        var litre = 0m; if (colLitre != -1) decimal.TryParse((ws.Cells[r,colLitre].Text ?? "").Replace(".", "").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out litre);
                        var tutar = 0m; if (colTutar != -1) decimal.TryParse((ws.Cells[r,colTutar].Text ?? "").Replace("₺"," ").Replace("TL"," ").Replace(".", "").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out tutar);
                        records.Add((dt.Date, dt, plate, kit, filo, litre, tutar));
                    }
                }

                // 2) Gün + Plaka bazında satırları üret ve ardışık farkları hesapla
                using var outPkg = new ExcelPackage();
                var outWs = outPkg.Workbook.Worksheets.Add("Mukerrer_Analiz");
                var headersOut = new[] { "Tarih", "Plaka", "Satış Sayısı", "Filo Adı", "Kit ID", "Litre", "Tutar", "Ortalama Litre",
                    "1-2","2-3","3-4","4-5","5-6","6-7","7-8","8-9","9-10" };
                for (int i = 0; i < headersOut.Length; i++) outWs.Cells[1,i+1].Value = headersOut[i];

                int rowOut = 2;
                foreach (var day in records.GroupBy(r => r.Date).OrderBy(g => g.Key))
                {
                    int groupStart = rowOut;
                    foreach (var g in day.GroupBy(r => NormalizePlate(r.Plaka)).OrderBy(g => g.Key))
                    {
                        var recordsForPlate = g.ToList();
                        var satisSayisi = recordsForPlate.Count;
                        if (satisSayisi < 2) continue; // sadece 2 ve üzeri

                        var plaka = recordsForPlate.First().Plaka;
                        var kitId = recordsForPlate.Select(x => x.KitId).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";
                        var filoAdi = recordsForPlate.Select(x => x.FiloAdi).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "";
                        var sumLitre = recordsForPlate.Sum(x => x.Litre);
                        var sumTutar = recordsForPlate.Sum(x => x.Tutar);
                        var ort = satisSayisi > 0 ? Math.Round(sumLitre / satisSayisi, 3) : 0m;

                        // Tarihi şimdilik boş bırak, grup sonunda merge edip yazacağız
                        outWs.Cells[rowOut,2].Value = plaka;
                        outWs.Cells[rowOut,3].Value = satisSayisi;
                        outWs.Cells[rowOut,4].Value = filoAdi;
                        outWs.Cells[rowOut,5].Value = kitId;
                        outWs.Cells[rowOut,6].Value = sumLitre;
                        outWs.Cells[rowOut,7].Value = sumTutar;
                        outWs.Cells[rowOut,8].Value = ort;

                        var tlist = recordsForPlate.Select(x => x.DateTime).OrderBy(x => x).ToList();
                        int maxPairs = Math.Min(9, tlist.Count - 1);
                        for (int i = 0; i < maxPairs; i++)
                        {
                            var span = tlist[i+1] - tlist[i];
                            outWs.Cells[rowOut, 9 + i].Value = span.ToString("hh\\:mm\\:ss");
                        }
                        rowOut++;
                    }
                    if (rowOut > groupStart)
                    {
                        // Tarihi gruplanmış biçimde yaz ve hücreleri birleştir
                        var dateStr = day.Key.ToString("dd.MM.yyyy");
                        int groupRows = rowOut - groupStart;
                        outWs.Cells[groupStart, 1, rowOut - 1, 1].Merge = true;
                        outWs.Cells[groupStart, 1].Value = $"{dateStr} (Toplam: {groupRows} satır)";
                        outWs.Cells[groupStart, 1].Style.VerticalAlignment = OfficeOpenXml.Style.ExcelVerticalAlignment.Center;
                        outWs.Cells[groupStart, 1].Style.Font.Bold = true;
                    }
                }

                outWs.Cells.AutoFitColumns();
                await outPkg.SaveAsAsync(new FileInfo(outputFilePath));
                return File.Exists(outputFilePath);
            }
            catch
            {
                return false;
            }
        }

        private static string NormalizePlate(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var chars = value.Where(char.IsLetterOrDigit).ToArray();
            return new string(chars).ToUpperInvariant();
        }

        private static string ExtractDateKey(string? mukerrerTarihCell)
        {
            if (string.IsNullOrWhiteSpace(mukerrerTarihCell)) return string.Empty;
            // Hücre "01.05.2025 (Toplam: 2 satır)" formatındaysa ilk tarih kısmını al
            var text = mukerrerTarihCell.Trim();
            // dd.MM.yyyy deseni ara
            var match = System.Text.RegularExpressions.Regex.Match(text, "(\\d{1,2}\\.\\d{1,2}\\.\\d{4})");
            if (match.Success) return DateTime.ParseExact(match.Groups[1].Value, "dd.MM.yyyy", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")).ToString("dd.MM.yyyy");
            // Son çare: ilk boşluk öncesini dene
            var first = text.Split(' ').FirstOrDefault() ?? text;
            DateTime dt;
            if (DateTime.TryParse(first, out dt)) return dt.ToString("dd.MM.yyyy");
            return text; // değişmeden döndür
        }

        private static async Task<bool> TryNormalizeMukerrerAsync(string inputFilePath, string outputFilePath)
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using var package = new ExcelPackage(new FileInfo(inputFilePath));
                var ws = package.Workbook.Worksheets.FirstOrDefault();
                if (ws == null || ws.Dimension == null) return false;

                int rows = ws.Dimension.Rows;
                int cols = ws.Dimension.Columns;

                // 1) Başlık satırını tespit et (üstteki "Günün Tarihi", "Rapor Tarihi" gibi açıklamaları atla)
                string Normalize(string s)
                {
                    s = (s ?? string.Empty).Trim().ToLowerInvariant();
                    s = s.Replace("ç","c").Replace("ğ","g").Replace("ı","i").Replace("ö","o").Replace("ş","s").Replace("ü","u").Replace("İ","i");
                    var sb = new System.Text.StringBuilder(s.Length);
                    foreach (var ch in s)
                    {
                        if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                    }
                    return sb.ToString();
                }

                var expectedTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "tarih","filokodu","filoadi","kitid","plaka","satissayisi","litre","tutar","grupadi","departman","marka"
                };
                var excludeTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                {
                    "gununtarihi","raportarihi"
                };

                int headerRow = 1;
                int scanLimit = Math.Min(50, rows);
                for (int r = 1; r <= scanLimit; r++)
                {
                    int matches = 0, excludes = 0;
                    for (int c = 1; c <= cols; c++)
                    {
                        var t = Normalize(ws.Cells[r, c].Text);
                        if (string.IsNullOrEmpty(t)) continue;
                        if (expectedTokens.Contains(t)) matches++;
                        if (excludeTokens.Contains(t)) excludes++;
                    }
                    // En az 4 gerçek başlık ismi ve hiç exclude anahtar sözcüğü olmamalı
                    if (matches >= 4 && excludes == 0)
                    {
                        headerRow = r;
                        break;
                    }
                }

                // 2) Tablo genişliğini başlık satırına göre belirle (sağdaki boş sütunları kırp)
                int maxCol = cols;
                while (maxCol > 1 && string.IsNullOrWhiteSpace(ws.Cells[headerRow, maxCol].Text)) maxCol--;

                // 3) Yalnızca başlık + veri satırlarını yeni sayfaya kopyala
                using var outPkg = new ExcelPackage();
                var outWs = outPkg.Workbook.Worksheets.Add("Detaylı_Veri");

                // Son dolu satırı bul (tabloyu takip eden boşlukları kırp)
                int lastRow = rows;
                bool rowHasData(int r)
                {
                    for (int c = 1; c <= maxCol; c++)
                    {
                        if (!string.IsNullOrWhiteSpace(ws.Cells[r, c].Text)) return true;
                    }
                    return false;
                }
                while (lastRow > headerRow && !rowHasData(lastRow)) lastRow--;

                int outRow = 1;
                for (int r = headerRow; r <= lastRow; r++)
                {
                    for (int c = 1; c <= maxCol; c++)
                    {
                        outWs.Cells[outRow, c].Value = ws.Cells[r, c].Text;
                    }
                    outRow++;
                }

                outWs.Cells.AutoFitColumns();

                // 4) İkinci sayfa: 2. ekranda gösterilen "analiz formatı"
                var proc = outPkg.Workbook.Worksheets.Add("Mukerrer_Analiz");

                // Başlıklar (kullanıcının istediği kolonlar)
                var procHeaders = new[] { "Tarih", "Plaka", "Satış Sayısı", "Filo Adı", "Kit ID", "Litre", "Tutar", "Ortalama Litre" };
                for (int i = 0; i < procHeaders.Length; i++) proc.Cells[1, i + 1].Value = procHeaders[i];
                using (var range = proc.Cells[1, 1, 1, procHeaders.Length])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightSteelBlue);
                }

                // Kaynak başlıklarda ilgili kolonların indeksini bul
                int findCol(string[] cands)
                {
                    for (int c = 1; c <= maxCol; c++)
                    {
                        var h = ws.Cells[headerRow, c].Text?.Trim() ?? string.Empty;
                        foreach (var cand in cands)
                        {
                            if (h.IndexOf(cand, StringComparison.OrdinalIgnoreCase) >= 0) return c;
                        }
                    }
                    return -1;
                }

                int colTarih = findCol(new[] { "Tarih" });
                int colPlaka = findCol(new[] { "Plaka" });
                int colSatisSayisi = findCol(new[] { "Satış Sayısı", "Satis Sayisi" });
                int colFiloAdi = findCol(new[] { "Filo Adı", "Filo Adi" });
                int colKitId = findCol(new[] { "Kit ID", "KitID" });
                int colLitre = findCol(new[] { "Litre" });
                int colTutar = findCol(new[] { "Tutar" });

                // Kaynak satırları modele aktar
                var procRows = new List<(DateTime? Date, string DateStr, string Plaka, int SatisSayisi, string FiloAdi, string KitId, decimal Litre, decimal Tutar, decimal Ortalama)>();
                for (int r = headerRow + 1; r <= lastRow; r++)
                {
                    string tarihText = colTarih == -1 ? string.Empty : ws.Cells[r, colTarih].Text?.Trim() ?? string.Empty;
                    DateTime dt; DateTime? dateVal = null; string dateStr = tarihText;
                    if (DateTime.TryParse(tarihText, out dt)) { dateVal = dt.Date; dateStr = dt.ToString("dd.MM.yyyy"); }
                    else if (DateTime.TryParseExact(tarihText, new []{"dd.MM.yyyy","d.M.yyyy"}, System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out dt)) { dateVal = dt.Date; dateStr = dt.ToString("dd.MM.yyyy"); }

                    string plaka = colPlaka == -1 ? string.Empty : ws.Cells[r, colPlaka].Text?.Trim() ?? string.Empty;
                    string filo = colFiloAdi == -1 ? string.Empty : ws.Cells[r, colFiloAdi].Text?.Trim() ?? string.Empty;
                    string kit = colKitId == -1 ? string.Empty : ws.Cells[r, colKitId].Text?.Trim() ?? string.Empty;
                    string satisStr = colSatisSayisi == -1 ? "" : ws.Cells[r, colSatisSayisi].Text?.Trim() ?? "";
                    int.TryParse((satisStr ?? string.Empty).Replace(".", "").Replace(",", ""), out var satisSayisi);
                    if (satisSayisi <= 0) satisSayisi = 1;

                    decimal TryParseTr(string t)
                    {
                        if (decimal.TryParse((t ?? string.Empty).Replace(".", "").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d))
                            return d;
                        return 0m;
                    }
                    var litre = colLitre == -1 ? 0m : TryParseTr(ws.Cells[r, colLitre].Text);
                    var tutar = colTutar == -1 ? 0m : TryParseTr(ws.Cells[r, colTutar].Text);
                    var ort = satisSayisi > 0 ? (litre / satisSayisi) : litre;
                    procRows.Add((dateVal, dateStr, plaka, satisSayisi, filo, kit, litre, tutar, Math.Round(ort, 3)));
                }

                // Tarihe göre grupla (geçmişten ileriye)
                int prow = 2;
                foreach (var grp in procRows.OrderBy(x => x.Date ?? DateTime.MaxValue)
                                         .GroupBy(x => x.DateStr))
                {
                    int groupStart = prow;
                    foreach (var item in grp)
                    {
                        proc.Cells[prow, 2].Value = item.Plaka;
                        proc.Cells[prow, 3].Value = item.SatisSayisi;
                        proc.Cells[prow, 4].Value = item.FiloAdi;
                        proc.Cells[prow, 5].Value = item.KitId;
                        proc.Cells[prow, 6].Value = item.Litre;
                        proc.Cells[prow, 7].Value = item.Tutar;
                        proc.Cells[prow, 8].Value = item.Ortalama;
                        prow++;
                    }
                    // Tarih hücresini grupla ve toplam sayıyı yaz (0-10L'deki gibi)
                    if (prow > groupStart)
                    {
                        proc.Cells[groupStart, 1, prow - 1, 1].Merge = true;
                        proc.Cells[groupStart, 1].Value = $"{grp.Key} (Toplam: {grp.Count()} satır)";
                        proc.Cells[groupStart, 1].Style.VerticalAlignment = OfficeOpenXml.Style.ExcelVerticalAlignment.Center;
                        proc.Cells[groupStart, 1].Style.Font.Bold = true;
                    }
                }
                proc.Cells.AutoFitColumns();

                await outPkg.SaveAsAsync(new FileInfo(outputFilePath));
                return File.Exists(outputFilePath);
            }
            catch
            {
                return false;
            }
        }

        public async Task<(bool success, string message, string error, List<object> data)> GetLatestMukerrerDataAsync(string? preferredFileName = null)
        {
            try
            {
                var scrapedDir = Path.Combine(Directory.GetCurrentDirectory(), "Data", "ScrapedFiles");
                string? excelPath = null;

                if (!string.IsNullOrWhiteSpace(preferredFileName))
                {
                    var candidate = Path.Combine(scrapedDir, preferredFileName);
                    if (File.Exists(candidate)) excelPath = candidate;
                }
                if (excelPath == null)
                {
                    // en yeni mukerrer_*.xlsx'ı bul
                    if (Directory.Exists(scrapedDir))
                    {
                        var latest = Directory.GetFiles(scrapedDir, "mukerrer_*.xlsx")
                                              .OrderByDescending(f => File.GetLastWriteTime(f))
                                              .FirstOrDefault();
                        if (!string.IsNullOrEmpty(latest)) excelPath = latest;
                    }
                }

                if (string.IsNullOrEmpty(excelPath) || !File.Exists(excelPath))
                {
                    return (false, "Mükerrer Excel dosyası bulunamadı", "Dosya mevcut değil", new List<object>());
                }

                var excelData = new List<object>();
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (var package = new ExcelPackage(new FileInfo(excelPath)))
                {
                    // Tabloda gösterim için öncelik: Mukerrer_Analiz
                    var worksheet = package.Workbook.Worksheets["Mukerrer_Analiz"]
                                   ?? package.Workbook.Worksheets["Detaylı_Veri"]
                                   ?? package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null || worksheet.Dimension == null)
                    {
                        return (false, "Excel sayfası okunamadı", "Worksheet yok", new List<object>());
                    }

                    int rows = worksheet.Dimension.Rows;
                    int cols = worksheet.Dimension.Columns;
                    // Basitçe ilk satırı başlık kabul et ve nesne listesi oluştur
                    var headers = new string[cols];
                    for (int c = 1; c <= cols; c++) headers[c - 1] = worksheet.Cells[1, c].Text?.Trim() ?? $"Kolon{c}";
                    for (int r = 2; r <= rows; r++)
                    {
                        var obj = new Dictionary<string, object?>();
                        for (int c = 1; c <= cols; c++) obj[headers[c - 1]] = worksheet.Cells[r, c].Text?.Trim();
                        // boş satırları atla
                        if (obj.Values.All(v => string.IsNullOrEmpty(v?.ToString()))) continue;
                        excelData.Add(obj);
                    }
                }

                return (true, "Excel verisi okundu", "", excelData);
            }
            catch (Exception ex)
            {
                return (false, "Mükerrer Excel verisi okunurken hata", ex.Message, new List<object>());
            }
        }

        private static async Task<bool> TryGenerate010LWithCSharpAsync(string inputFilePath, string outputFilePath)
        {
            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using var package = new ExcelPackage(new FileInfo(inputFilePath));
                var ws = package.Workbook.Worksheets.FirstOrDefault();
                if (ws == null || ws.Dimension == null) return false;

                // Başlık satırını tespit et (ilk 50 satır içinde 'Litre' benzeri bir hücre arar)
                int rows = ws.Dimension.Rows;
                int cols = ws.Dimension.Columns;
                int headerRow = 1;
                int headerDetectLimit = Math.Min(50, rows);
                bool headerFound = false;
                for (int r = 1; r <= headerDetectLimit && !headerFound; r++)
                {
                    for (int c = 1; c <= cols; c++)
                    {
                        var t = ws.Cells[r, c].Text?.Trim() ?? string.Empty;
                        if (t.Length == 0) continue;
                        var tn = t.ToLowerInvariant();
                        if (tn.Contains("litre"))
                        {
                            headerRow = r;
                            headerFound = true;
                            break;
                        }
                    }
                }

                // Normalizasyon: Türkçe karakterleri sadeleştir, boşluk/altçizgi/işaretleri kaldır
                string Normalize(string s)
                {
                    s = (s ?? string.Empty).Trim().ToLowerInvariant();
                    s = s
                        .Replace("ç", "c").Replace("ğ", "g").Replace("ı", "i").Replace("ö", "o").Replace("ş", "s").Replace("ü", "u")
                        .Replace("İ", "i");
                    var sb = new StringBuilder();
                    foreach (var ch in s)
                    {
                        if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                    }
                    return sb.ToString();
                }

                var normHeaderToIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                var rawHeaderToIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int c = 1; c <= cols; c++)
                {
                    var header = ws.Cells[headerRow, c].Text?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(header)) continue;
                    var norm = Normalize(header);
                    if (!normHeaderToIndex.ContainsKey(norm)) normHeaderToIndex[norm] = c;
                    if (!rawHeaderToIndex.ContainsKey(header)) rawHeaderToIndex[header] = c;
                }

                int FindByCandidates(IEnumerable<string> candidates)
                {
                    foreach (var cand in candidates)
                    {
                        var normCand = Normalize(cand);
                        if (normHeaderToIndex.TryGetValue(normCand, out var idx)) return idx;
                        // partial contains
                        foreach (var kv in normHeaderToIndex)
                        {
                            if (kv.Key.Contains(normCand)) return kv.Value;
                        }
                    }
                    return -1;
                }

                int colLitre = FindByCandidates(new[] { "Litre", "Litre (L)", "Miktar", "Dolum Miktari", "LitreMiktari" });
                if (colLitre == -1) return false;

                int colStart = FindByCandidates(new[] { "Satış Başlangıç", "Satis Baslangic", "Baslangic Tarihi", "Baslangic", "Satis Baslangic Tarihi" });
                int colEnd = FindByCandidates(new[] { "Satış Bitiş", "Satis Bitis", "Bitis Tarihi", "Bitis", "Satis Bitis Tarihi" });
                int colPlaka = FindByCandidates(new[] { "Plaka", "Arac Plaka", "PlakaNo" });
                int colTutar = FindByCandidates(new[] { "Tutar", "Tutar (TL)", "Toplam Tutar" });
                int colIstasyon = FindByCandidates(new[] { "İstasyon Adı", "Istasyon Adi", "Istasyon", "IstasyonAdi" });
                int colFilo = FindByCandidates(new[] { "Filo Adı", "Filo Adi", "Filo" });

                // Kayıtları oku ve modelle
                var records = new List<(DateTime? Date, string DateStr, string SatisBaslangic, string SatisBitis, string Plaka, decimal Litre, decimal Tutar, string IstasyonAdi, string FiloAdi)>();
                for (int r = headerRow + 1; r <= rows; r++)
                {
                    var litreText = ws.Cells[r, colLitre].Text?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(litreText)) continue;
                    if (!decimal.TryParse(litreText.Replace(".", "").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var litre))
                        continue;
                    if (litre <= 0 || litre > 10) continue;

                    var startText = colStart == -1 ? "" : (ws.Cells[r, colStart].Text?.Trim() ?? "");
                    var endText = colEnd == -1 ? "" : (ws.Cells[r, colEnd].Text?.Trim() ?? "");
                    DateTime dt;
                    string dateStr;
                    DateTime? dateVal = null;
                    if (DateTime.TryParse(startText, out dt)) { dateVal = dt.Date; dateStr = dt.ToString("dd.MM.yyyy"); }
                    else {
                        dateStr = (startText?.Length >= 10 ? startText.Substring(0, 10) : startText);
                        if (DateTime.TryParseExact(dateStr, new []{"dd.MM.yyyy","d.M.yyyy"}, new System.Globalization.CultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out dt))
                            dateVal = dt.Date;
                    }

                    var plakaVal = colPlaka == -1 ? "" : (ws.Cells[r, colPlaka].Text?.Trim() ?? "");
                    var tutarText = colTutar == -1 ? "" : (ws.Cells[r, colTutar].Text?.Trim() ?? "");
                    decimal.TryParse((tutarText ?? "").Replace(".", "").Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var tutar);
                    var istasyonVal = colIstasyon == -1 ? "" : (ws.Cells[r, colIstasyon].Text?.Trim() ?? "");
                    var filoVal = colFilo == -1 ? "" : (ws.Cells[r, colFilo].Text?.Trim() ?? "");

                    records.Add((dateVal, dateStr, startText, endText, plakaVal, litre, tutar, istasyonVal, filoVal));
                }

                // Çıkış dosyası
                using var outPkg = new ExcelPackage();

                // 1) Grup görünümü (isteğinize uygun)
                var groupWs = outPkg.Workbook.Worksheets.Add("0-10L_Grup");
                var groupHeaders = new[] { "Tarih", "Satış Başlangıç", "Satış Bitiş", "Plaka", "Litre", "Tutar", "İstasyon Adı", "Filo Adı" };
                for (int i = 0; i < groupHeaders.Length; i++) groupWs.Cells[1, i + 1].Value = groupHeaders[i];
                using (var range = groupWs.Cells[1, 1, 1, groupHeaders.Length])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                }

                int curRow = 2;
                foreach (var grp in records
                             .GroupBy(x => x.DateStr)
                             .OrderBy(g => g.Min(r => r.Date ?? DateTime.MaxValue)))
                {
                    int groupStart = curRow;
                    foreach (var rec in grp)
                    {
                        groupWs.Cells[curRow, 2].Value = rec.SatisBaslangic;
                        groupWs.Cells[curRow, 3].Value = rec.SatisBitis;
                        groupWs.Cells[curRow, 4].Value = rec.Plaka;
                        groupWs.Cells[curRow, 5].Value = rec.Litre;
                        groupWs.Cells[curRow, 6].Value = rec.Tutar;
                        groupWs.Cells[curRow, 7].Value = rec.IstasyonAdi;
                        groupWs.Cells[curRow, 8].Value = rec.FiloAdi;
                        curRow++;
                    }
                    if (curRow > groupStart)
                    {
                        // Tarih hücresini grupla ve toplamı yaz
                        groupWs.Cells[groupStart, 1, curRow - 1, 1].Merge = true;
                        groupWs.Cells[groupStart, 1].Value = $"{grp.Key} (Toplam: {grp.Count()} doldurum)";
                        groupWs.Cells[groupStart, 1].Style.VerticalAlignment = OfficeOpenXml.Style.ExcelVerticalAlignment.Center;
                        groupWs.Cells[groupStart, 1].Style.Font.Bold = true;
                    }
                    // 2 satır boşluk
                    curRow += 2;
                }
                groupWs.Cells.AutoFitColumns();

                // 2) Düz detay sayfası
                var outWs = outPkg.Workbook.Worksheets.Add("Detaylı_Veri");
                var headers = new[] { "Satış Başlangıç", "Satış Bitiş", "Plaka", "Litre", "Tutar", "İstasyon Adı", "Filo Adı" };
                for (int i = 0; i < headers.Length; i++) outWs.Cells[1, i + 1].Value = headers[i];
                using (var range = outWs.Cells[1, 1, 1, headers.Length])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                }
                int outRow = 2;
                foreach (var rec in records)
                {
                    outWs.Cells[outRow, 1].Value = rec.SatisBaslangic;
                    outWs.Cells[outRow, 2].Value = rec.SatisBitis;
                    outWs.Cells[outRow, 3].Value = rec.Plaka;
                    outWs.Cells[outRow, 4].Value = rec.Litre;
                    outWs.Cells[outRow, 5].Value = rec.Tutar;
                    outWs.Cells[outRow, 6].Value = rec.IstasyonAdi;
                    outWs.Cells[outRow, 7].Value = rec.FiloAdi;
                    outRow++;
                }
                outWs.Cells.AutoFitColumns();

                // İlk sayfayı grup görünümü yap
                outPkg.Workbook.View.ActiveTab = 0;
                await outPkg.SaveAsAsync(new FileInfo(outputFilePath));
                return File.Exists(outputFilePath);
            }
            catch
            {
                return false;
            }
        }

        private static int FindColumnIndex(Dictionary<string, int> headerMap, IEnumerable<string> candidates)
        {
            foreach (var c in candidates)
            {
                foreach (var kv in headerMap)
                {
                    if (string.Equals(kv.Key, c, StringComparison.OrdinalIgnoreCase))
                        return kv.Value;
                }
                // partial match
                foreach (var kv in headerMap)
                {
                    if (kv.Key.Replace(" ", "").IndexOf(c.Replace(" ", ""), StringComparison.OrdinalIgnoreCase) >= 0)
                        return kv.Value;
                }
            }
            return -1;
        }

        public async Task<(string output, string error, bool excelGenerated)> RunPythonAnalysisAsync()
        {
            if (_isAnalysisRunning)
            {
                return ("", "Analiz zaten çalışıyor", false);
            }

            _isAnalysisRunning = true;
            
            try
            {
                // Python script'inin yolunu belirle
                var pythonScriptPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "WsqlconnectionAnalysis", "yakit_analiz.py");
                
                if (!File.Exists(pythonScriptPath))
                {
                    // Alternatif yol dene
                    pythonScriptPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "WsqlconnectionAnalysis", "yakit_analiz.py");
                    
                    if (!File.Exists(pythonScriptPath))
                    {
                        return ("", $"Python script dosyası bulunamadı: {pythonScriptPath}", false);
                    }
                }

                // Python process'ini başlat
                var startInfo = new ProcessStartInfo
                {
                    FileName = "py",
                    Arguments = $"\"{pythonScriptPath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };

                using var process = new Process { StartInfo = startInfo };
                
                var outputBuilder = new StringBuilder();
                var errorBuilder = new StringBuilder();

                process.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        outputBuilder.AppendLine(e.Data);
                        Console.WriteLine($"Python Output: {e.Data}");
                    }
                };

                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        errorBuilder.AppendLine(e.Data);
                        Console.WriteLine($"Python Error: {e.Data}");
                    }
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                
                await process.WaitForExitAsync();

                var output = outputBuilder.ToString();
                var error = errorBuilder.ToString();
                
                // Excel dosyasının oluşturulup oluşturulmadığını kontrol et
                var excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "WsqlconnectionAnalysis", "yakit_analiz_sade_new.xlsx");
                if (!File.Exists(excelPath))
                {
                    excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "WsqlconnectionAnalysis", "yakit_analiz_sade_new.xlsx");
                }
                
                var excelGenerated = File.Exists(excelPath);
                
                _lastAnalysisTime = DateTime.Now;
                _isAnalysisRunning = false;
                
                return (output, error, excelGenerated);
            }
            catch (Exception ex)
            {
                _isAnalysisRunning = false;
                return ("", $"Hata: {ex.Message}", false);
            }
        }

        public async Task<(bool success, string message, string error, object? result)> RunDynamicAnalysisAsync(DateTime startDate, DateTime endDate)
        {
            if (_isAnalysisRunning)
            {
                return (false, "Analiz zaten çalışıyor", "", null);
            }

            _isAnalysisRunning = true;
            
            try
            {
                Console.WriteLine($"Dinamik analiz başlatılıyor: {startDate:yyyy-MM-dd} - {endDate:yyyy-MM-dd}");

                // 1. Web scraping ile veri çek
                var scrapingResult = await _webScrapingService.ScrapeFiloSatisDataAsync(startDate, endDate);
                
                if (!scrapingResult.success)
                {
                    _isAnalysisRunning = false;
                    return (false, "Web scraping başarısız", scrapingResult.message, null);
                }

                Console.WriteLine($"Web scraping tamamlandı: {scrapingResult.data}");

                // 2. Python analizi çalıştır
                var pythonResult = await RunDynamicPythonAnalysisAsync(startDate, endDate, scrapingResult.data);
                
                if (!pythonResult.success)
                {
                    _isAnalysisRunning = false;
                    return (false, "Python analizi başarısız", pythonResult.error, null);
                }

                _lastAnalysisTime = DateTime.Now;
                _isAnalysisRunning = false;
                
                return (true, "Analiz başarıyla tamamlandı", "", pythonResult.result);
            }
            catch (Exception ex)
            {
                _isAnalysisRunning = false;
                return (false, "Analiz sırasında hata oluştu", ex.Message, null);
            }
        }

        private async Task<(bool success, string error, object? result)> RunDynamicPythonAnalysisAsync(DateTime startDate, DateTime endDate, string inputFilePath)
        {
            try
            {
                // Python script'inin yolunu belirle
                var pythonScriptPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "0-10LMHTanaliz", "yakit_analiz_dynamic.py");
                
                if (!File.Exists(pythonScriptPath))
                {
                    // Alternatif yol dene
                    pythonScriptPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "0-10LMHTanaliz", "yakit_analiz_dynamic.py");
                    
                    if (!File.Exists(pythonScriptPath))
                    {
                        return (false, $"Python script dosyası bulunamadı: {pythonScriptPath}", null);
                    }
                }

                // Python process'ini başlat
                var startInfo = new ProcessStartInfo
                {
                    FileName = "py",
                    Arguments = $"\"{pythonScriptPath}\" \"{startDate:yyyy-MM-dd}\" \"{endDate:yyyy-MM-dd}\" \"{inputFilePath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = Path.GetDirectoryName(pythonScriptPath) ?? Directory.GetCurrentDirectory()
                };

                using var process = new Process { StartInfo = startInfo };
                
                var outputBuilder = new StringBuilder();
                var errorBuilder = new StringBuilder();

                process.OutputDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        outputBuilder.AppendLine(e.Data);
                        Console.WriteLine($"Python Output: {e.Data}");
                    }
                };

                process.ErrorDataReceived += (sender, e) =>
                {
                    if (e.Data != null)
                    {
                        errorBuilder.AppendLine(e.Data);
                        Console.WriteLine($"Python Error: {e.Data}");
                    }
                };

                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                
                await process.WaitForExitAsync();

                var output = outputBuilder.ToString();
                var error = errorBuilder.ToString();

                if (process.ExitCode != 0)
                {
                    return (false, $"Python analizi başarısız (Exit Code: {process.ExitCode}): {error}", null);
                }

                // JSON sonuç dosyasını oku - Python script'inin çalıştığı dizinde ara
                var jsonFileName = $"analiz_ozeti_{startDate:yyyy-MM-dd}_{endDate:yyyy-MM-dd}.json";
                var pythonDir = Path.GetDirectoryName(pythonScriptPath) ?? Directory.GetCurrentDirectory();
                var jsonFilePath = Path.Combine(pythonDir, jsonFileName);
                
                if (File.Exists(jsonFilePath))
                {
                    var jsonContent = await File.ReadAllTextAsync(jsonFilePath, Encoding.UTF8);
                    var result = JsonSerializer.Deserialize<object>(jsonContent);
                    return (true, "", result);
                }
                else
                {
                    return (false, $"JSON sonuç dosyası bulunamadı: {jsonFilePath}", null);
                }
            }
            catch (Exception ex)
            {
                return (false, $"Python analizi sırasında hata: {ex.Message}", null);
            }
        }

        public object GetPythonAnalysisStatusAsync()
        {
            var excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "WsqlconnectionAnalysis", "yakit_analiz_sade_new.xlsx");
            if (!System.IO.File.Exists(excelPath))
            {
                excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "WsqlconnectionAnalysis", "yakit_analiz_sade_new.xlsx");
            }

            return new
            {
                isRunning = _isAnalysisRunning,
                lastAnalysisTime = _lastAnalysisTime,
                excelExists = System.IO.File.Exists(excelPath),
                excelPath = excelPath,
                excelLastModified = System.IO.File.Exists(excelPath) ? System.IO.File.GetLastWriteTime(excelPath) : (DateTime?)null
            };
        }

        public async Task<(bool success, string message, string error, List<object> data)> GetLatestExcelDataAsync(string? preferredFileName = null)
        {
            try
            {
                // 1) Öncelikle 0-10L analiz çıktısını arayın
                var scrapedDir = Path.Combine(Directory.GetCurrentDirectory(), "Data", "ScrapedFiles");
                string? excelPath = null;

                // Tercih edilen bir dosya adı geldiyse önce onu dene
                if (!string.IsNullOrWhiteSpace(preferredFileName))
                {
                    var candidate = Path.Combine(scrapedDir, preferredFileName);
                    if (File.Exists(candidate)) excelPath = candidate;
                }
                if (excelPath == null)
                {
                    excelPath = Path.Combine(scrapedDir, "0-10L analiz.xlsx");
                }

                if (!File.Exists(excelPath))
                {
                    // Son indirilen/üretilen xlsx'i bul (en yeni)
                    if (Directory.Exists(scrapedDir))
                    {
                        var latest = Directory.GetFiles(scrapedDir, "*.xlsx")
                                              .OrderByDescending(f => File.GetLastWriteTime(f))
                                              .FirstOrDefault();
                        if (!string.IsNullOrEmpty(latest)) excelPath = latest;
                    }
                }

                // 2) Eski konuma geri dönüş (geriye uyumluluk)
                if (string.IsNullOrEmpty(excelPath) || !File.Exists(excelPath))
                {
                    excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "WsqlconnectionAnalysis", "yakit_analiz_sade_new.xlsx");
                    if (!File.Exists(excelPath))
                    {
                        excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "WsqlconnectionAnalysis", "yakit_analiz_sade_new.xlsx");
                    }
                }

                if (string.IsNullOrEmpty(excelPath) || !File.Exists(excelPath))
                {
                    return (false, "Excel dosyası bulunamadı", "Dosya mevcut değil", new List<object>());
                }

                var excelData = new List<object>();

                // EPPlus lisansını ayarla
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(new FileInfo(excelPath)))
                {
                    // Çalışma sayfasını esnek seç: Öncelik "Detaylı_Veri", yoksa ilk sayfa
                    var worksheet = package.Workbook.Worksheets["Detaylı_Veri"]
                                   ?? package.Workbook.Worksheets["Detayli_Veri"]
                                   ?? package.Workbook.Worksheets.FirstOrDefault();
                    if (worksheet == null || worksheet.Dimension == null)
                    {
                        return (false, "Excel sayfası okunamadı", "Worksheet bulunamadı", new List<object>());
                    }

                    // Bazı dosyalarda üstte görsel/logo vs. olabilir; başlığı bulmak için ilk 10 satırı tarayalım
                    int rows = worksheet.Dimension.Rows;
                    int cols = worksheet.Dimension.Columns;

                    // Başlık satırını tespit et (satırda en az 3 anlamlı başlık var ise onu başlık say)
                    int headerRow = 1;
                    for (int r = 1; r <= Math.Min(10, rows); r++)
                    {
                        int nonEmpty = 0;
                        for (int c = 1; c <= cols; c++)
                        {
                            var txt = worksheet.Cells[r, c].Text?.Trim();
                            if (!string.IsNullOrWhiteSpace(txt)) nonEmpty++;
                        }
                        if (nonEmpty >= 3) { headerRow = r; break; }
                    }

                    // Başlık satırını ve harita fonksiyonlarını hazırla
                    string Normalize(string s)
                    {
                        s = (s ?? string.Empty).Trim().ToLowerInvariant();
                        s = s.Replace("ç","c").Replace("ğ","g").Replace("ı","i").Replace("ö","o").Replace("ş","s").Replace("ü","u");
                        var sb = new System.Text.StringBuilder();
                        foreach (var ch in s) if (char.IsLetterOrDigit(ch)) sb.Append(ch);
                        return sb.ToString();
                    }

                    var headerMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    for (int c = 1; c <= cols; c++)
                    {
                        var h = worksheet.Cells[headerRow, c].Text?.Trim() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(h)) continue;
                        var norm = Normalize(h);
                        if (!headerMap.ContainsKey(norm)) headerMap[norm] = c;
                    }

                    int Find(params string[] keys)
                    {
                        foreach (var k in keys)
                        {
                            var nk = Normalize(k);
                            if (headerMap.TryGetValue(nk, out var idx)) return idx;
                            foreach (var kv in headerMap)
                            {
                                if (kv.Key.Contains(nk)) return kv.Value;
                            }
                        }
                        return -1;
                    }

                    // Olası sütunlar (Excel başlıklarına birebir uyum)
                    int colTarih = Find("Tarih");
                    int colSaat = Find("Saat");
                    int colDakika = Find("Dakika");
                    int colSaniye = Find("Saniye");
                    int colSatisBas = Find("Satış Başlangıç", "Satis Baslangic");
                    int colSatisBit = Find("Satış Bitiş", "Satis Bitis");
                    int colPlaka = Find("Plaka");
                    int colLitre = Find("Litre", "Miktar");
                    int colTutar = Find("Tutar", "Tutar (TL)");
                    int colIstasyon = Find("İstasyon Adı", "Istasyon Adi", "Istasyon");
                    int colFilo = Find("Filo Adı", "Filo Adi", "Filo");
                    int colPompa = Find("Pompa Adı", "Pompacı Adı", "PompaAdi");

                    // Geçici tip: sıralama anahtarı ile birlikte topla
                    var tempRows = new List<(DateTime? SortDate, string Tarih, string SatisBaslangic, string SatisBitis, string Plaka, decimal Litre, decimal Tutar, string IstasyonAdi, string FiloAdi, string PompaAdi)>();

                    for (int r = headerRow + 1; r <= rows; r++)
                    {
                        try
                        {
                            string tarih = worksheet.Cells[r, colTarih > 0 ? colTarih : (colSatisBas > 0 ? colSatisBas : 1)].Text?.Trim() ?? string.Empty;
                            // Tarih değerinde parantez içi toplam yazıyorsa temizle
                            if (!string.IsNullOrEmpty(tarih) && tarih.Contains("(Toplam:"))
                                tarih = tarih.Split('(')[0].Trim();

                            string saatStr = colSaat > 0 ? (worksheet.Cells[r, colSaat].Text?.Trim() ?? "") : "";
                            string dakikaStr = colDakika > 0 ? (worksheet.Cells[r, colDakika].Text?.Trim() ?? "") : "";
                            string saniyeStr = colSaniye > 0 ? (worksheet.Cells[r, colSaniye].Text?.Trim() ?? "") : "";
                            string satisBas = colSatisBas > 0 ? (worksheet.Cells[r, colSatisBas].Text?.Trim() ?? "") : "";
                            string satisBit = colSatisBit > 0 ? (worksheet.Cells[r, colSatisBit].Text?.Trim() ?? "") : "";
                            string plaka = colPlaka > 0 ? (worksheet.Cells[r, colPlaka].Text?.Trim() ?? "") : "";

                            decimal litre = 0;
                            if (colLitre > 0)
                            {
                                var litText = worksheet.Cells[r, colLitre].Text?.Trim() ?? "";
                                decimal.TryParse(litText.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out litre);
                            }

                            decimal tutar = 0;
                            if (colTutar > 0)
                            {
                                var tutText = worksheet.Cells[r, colTutar].Text?.Trim() ?? "";
                                tutText = tutText.Replace("₺", "").Replace("TL", "");
                                decimal.TryParse(tutText.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out tutar);
                            }

                            string istasyonAdi = colIstasyon > 0 ? (worksheet.Cells[r, colIstasyon].Text?.Trim() ?? "") : "";
                            string filoAdi = colFilo > 0 ? (worksheet.Cells[r, colFilo].Text?.Trim() ?? "") : "";
                            string pompaAdi = colPompa > 0 ? (worksheet.Cells[r, colPompa].Text?.Trim() ?? "") : "";

                            // Boş veya ayırıcı satırları atla (tarih boş ve litre=0 ise)
                            if (string.IsNullOrWhiteSpace(tarih) && litre == 0)
                                continue;

                            // Sıralama anahtarı: Satış Başlangıç > Tarih
                            DateTime? sortDate = null;
                            if (DateTime.TryParse(satisBas, out var sb)) sortDate = sb;
                            else if (DateTime.TryParse(tarih, out var td)) sortDate = td;

                            tempRows.Add((sortDate, tarih, satisBas, satisBit, plaka, litre, tutar, istasyonAdi, filoAdi, pompaAdi));
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Satır {r} işlenirken hata: {ex.Message}");
                            continue;
                        }
                    }

                    // İstenen sıralama: ilk satıştan son satışa (artan)
                    foreach (var row in tempRows.OrderBy(t => t.SortDate ?? DateTime.MaxValue))
                    {
                        excelData.Add(new
                        {
                            tarih = row.Tarih,
                            satisBaslangic = row.SatisBaslangic,
                            satisBitis = row.SatisBitis,
                            plaka = row.Plaka,
                            litre = row.Litre,
                            tutar = row.Tutar,
                            istasyonAdi = row.IstasyonAdi,
                            filoAdi = row.FiloAdi,
                            pompaAdi = row.PompaAdi
                        });
                    }
                }

                return (true, "Excel verisi başarıyla okundu", "", excelData);
            }
            catch (Exception ex)
            {
                return (false, "Excel verisi okunurken hata oluştu", ex.Message, new List<object>());
            }
        }

        public async Task<(bool success, string message, string error, List<object> data)> GetLatestTankStatusDataAsync(string? preferredFileName = null)
        {
            try
            {
                var scrapedDir = Path.Combine(Directory.GetCurrentDirectory(), "Data", "ScrapedFiles");
                string? excelPath = null;
                if (!string.IsNullOrWhiteSpace(preferredFileName))
                {
                    // Yalnızca .xlsx dosyalarını hedefle; .crdownload varsa indirme sürüyor demektir
                    var preferred = preferredFileName.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase)
                        ? preferredFileName.Replace(".crdownload", ".xlsx")
                        : preferredFileName;
                    var candidate = Path.Combine(scrapedDir, preferred);
                    if (File.Exists(candidate) && Path.GetExtension(candidate).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
                    {
                        excelPath = candidate;
                    }
                }
                if (excelPath == null && Directory.Exists(scrapedDir))
                {
                    // En yeni .xlsx dosyasını al
                    var xlsxFiles = Directory.GetFiles(scrapedDir, "tank_son_durum_*.xlsx")
                                             .OrderByDescending(File.GetLastWriteTime)
                                             .ToList();
                    excelPath = xlsxFiles.FirstOrDefault();
                }

                if (string.IsNullOrEmpty(excelPath) || !File.Exists(excelPath))
                    return (false, "Tank Excel dosyası bulunamadı", "Dosya yok", new List<object>());

                var rows = new List<object>();
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using (var pkg = new ExcelPackage(new FileInfo(excelPath)))
                {
                    // Tank sayfasını seçmeye çalış
                    var ws = pkg.Workbook.Worksheets.FirstOrDefault(s => (s.Name ?? string.Empty).ToLowerInvariant().Contains("tank"))
                             ?? pkg.Workbook.Worksheets.FirstOrDefault();
                    if (ws == null || ws.Dimension == null) return (false, "Worksheet yok", "", new List<object>());
                    int rowsCount = ws.Dimension.Rows, colsCount = ws.Dimension.Columns;
                    // Başlık satırını bul (ilk 50 satır taranır)
                    int headerRow = 1; int bestScore = -1;
                    string[] keys = new [] { "ist", "istasyon", "tank", "ürün", "urun", "kapasite", "yakıt", "yakit", "tarih" };
                    for (int r = 1; r <= Math.Min(50, rowsCount); r++)
                    {
                        int score = 0;
                        for (int c = 1; c <= colsCount; c++)
                        {
                            var t = ws.Cells[r,c].Text?.Trim().ToLowerInvariant() ?? string.Empty;
                            foreach (var k in keys) { if (t.Contains(k)) { score++; break; } }
                        }
                        if (score > bestScore) { bestScore = score; headerRow = r; }
                    }
                    var headers = new string[colsCount];
                    for (int c = 1; c <= colsCount; c++) headers[c-1] = ws.Cells[headerRow,c].Text?.Trim() ?? $"Kolon{c}";

                    int FindCol(params string[] cands)
                    {
                        foreach (var cand in cands)
                        {
                            for (int c = 1; c <= colsCount; c++)
                            {
                                var h = headers[c-1];
                                if (h.IndexOf(cand, StringComparison.OrdinalIgnoreCase) >= 0) return c;
                            }
                        }
                        return -1;
                    }

                    int colIstKod = FindCol("İst. Kod", "Ist Kod", "İst Kod", "Ist Kod", "İstasyon Kod", "Istasyon Kod");
                    int colIstAdi = FindCol("İstasyon Adı", "Istasyon Adi", "İstasyon", "Istasyon");
                    int colTankNo = FindCol("Tank", "Tank No");
                    int colUrun = FindCol("Ürün", "Urun");
                    int colKapasite = FindCol("Kapasitesi", "Kapasite");
                    int colYakitBrut = FindCol("Yakıt (Brüt lt)", "Yakit (Brut lt)", "Brüt", "Brut");
                    int colYakitNet = FindCol("Yakıt (Net lt)", "Yakit (Net lt)", "Net");
                    int colSehir = FindCol("Şehir", "Sehir");
                    int colIlce = FindCol("İlçe", "Ilce");
                    int colDurumTarihi = FindCol("Durum Tarihi", "Tarih");
                    int colSuSeviye = FindCol("SuSeviyeMM", "SuSeviye", "Su Seviye", "Su Seviyesi", "Su (mm)");
                    int colSicaklik = FindCol("Sıcaklık", "Sicaklik");
                    int colSuDurum = FindCol("Su Durum", "Su Durumu");
                    int colYakitDurum = FindCol("Yakıt Durum", "Yakit Durum", "Yakıt Durum", "Yakit Durum");

                    for (int r = headerRow + 1; r <= rowsCount; r++)
                    {
                        string istKod = colIstKod > 0 ? ws.Cells[r,colIstKod].Text?.Trim() ?? "" : "";
                        string istAdi = colIstAdi > 0 ? ws.Cells[r,colIstAdi].Text?.Trim() ?? "" : "";
                        string tankNo = colTankNo > 0 ? ws.Cells[r,colTankNo].Text?.Trim() ?? "" : "";
                        string urun = colUrun > 0 ? ws.Cells[r,colUrun].Text?.Trim() ?? "" : "";
                        string kapasite = colKapasite > 0 ? ws.Cells[r,colKapasite].Text?.Trim() ?? "" : "";
                        string brut = colYakitBrut > 0 ? ws.Cells[r,colYakitBrut].Text?.Trim() ?? "" : "";
                        string net = colYakitNet > 0 ? ws.Cells[r,colYakitNet].Text?.Trim() ?? "" : "";
                        string sehir = colSehir > 0 ? ws.Cells[r,colSehir].Text?.Trim() ?? "" : "";
                        string ilce = colIlce > 0 ? ws.Cells[r,colIlce].Text?.Trim() ?? "" : "";
                        string tarih = colDurumTarihi > 0 ? ws.Cells[r,colDurumTarihi].Text?.Trim() ?? "" : "";
                        string suSeviye = colSuSeviye > 0 ? ws.Cells[r,colSuSeviye].Text?.Trim() ?? "" : "";
                        string sicaklik = colSicaklik > 0 ? ws.Cells[r,colSicaklik].Text?.Trim() ?? "" : "";
                        string suDurum = colSuDurum > 0 ? ws.Cells[r,colSuDurum].Text?.Trim() ?? "" : "";
                        string yakitDurum = colYakitDurum > 0 ? ws.Cells[r,colYakitDurum].Text?.Trim() ?? "" : "";

                        // Basit doluluk yüzdesi (net/kapasite)
                        decimal.TryParse(net.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var netVal);
                        decimal.TryParse(kapasite.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var kapVal);
                        var yuzde = kapVal > 0 ? Math.Round((netVal/kapVal)*100m, 0) : 0m;

                        rows.Add(new {
                            IstasyonKodu = istKod,
                            IstasyonAdi = istAdi,
                            TankNo = tankNo,
                            Urun = urun,
                            Kapasite = kapasite,
                            YakitNetLt = net,
                            YakitBrutLt = brut,
                            Sehir = sehir,
                            Ilce = ilce,
                            DurumTarihi = tarih,
                            DolulukYuzdesi = yuzde,
                            SuSeviyeMM = suSeviye,
                            Sicaklik = sicaklik,
                            SuDurum = suDurum,
                            YakitDurum = yakitDurum
                        });
                    }
                }

                // Eğer satır yoksa veya dosya anormal derecede küçükse, bir önceki geçerli dosyayı dene
                var fileInfo = new FileInfo(excelPath);
                if ((rows.Count == 0 || fileInfo.Length < 20000) && Directory.Exists(scrapedDir))
                {
                    var candidates = Directory.GetFiles(scrapedDir, "tank_son_durum_*.xlsx")
                                              .OrderByDescending(File.GetLastWriteTime)
                                              .Skip(1) // şu anki dosyayı atla
                                              .Take(5)
                                              .ToList();
                    foreach (var altPath in candidates)
                    {
                        try
                        {
                            var altRows = new List<object>();
                            using (var altPkg = new ExcelPackage(new FileInfo(altPath)))
                            {
                                var ws2 = altPkg.Workbook.Worksheets.FirstOrDefault(s => (s.Name ?? string.Empty).ToLowerInvariant().Contains("tank"))
                                          ?? altPkg.Workbook.Worksheets.FirstOrDefault();
                                if (ws2 == null || ws2.Dimension == null) continue;
                                int rowsCount2 = ws2.Dimension.Rows, colsCount2 = ws2.Dimension.Columns;
                                int headerRow2 = 1; int bestScore2 = -1;
                                string[] keys2 = new [] { "ist", "istasyon", "tank", "ürün", "urun", "kapasite", "yakıt", "yakit", "tarih" };
                                for (int r = 1; r <= Math.Min(50, rowsCount2); r++)
                                {
                                    int score = 0;
                                    for (int c = 1; c <= colsCount2; c++)
                                    {
                                        var t = ws2.Cells[r,c].Text?.Trim().ToLowerInvariant() ?? string.Empty;
                                        foreach (var k in keys2) { if (t.Contains(k)) { score++; break; } }
                                    }
                                    if (score > bestScore2) { bestScore2 = score; headerRow2 = r; }
                                }
                                var headers2 = new string[colsCount2];
                                for (int c = 1; c <= colsCount2; c++) headers2[c-1] = ws2.Cells[headerRow2,c].Text?.Trim() ?? $"Kolon{c}";
                                int FindCol2(params string[] cands)
                                {
                                    foreach (var cand in cands)
                                    {
                                        for (int c = 1; c <= colsCount2; c++)
                                        {
                                            var h = headers2[c-1];
                                            if (h.IndexOf(cand, StringComparison.OrdinalIgnoreCase) >= 0) return c;
                                        }
                                    }
                                    return -1;
                                }
                                int colIstKod2 = FindCol2("İst. Kod", "Ist Kod", "İst Kod", "Ist Kod", "İstasyon Kod", "Istasyon Kod");
                                int colIstAdi2 = FindCol2("İstasyon Adı", "Istasyon Adi", "İstasyon", "Istasyon");
                                int colTankNo2 = FindCol2("Tank", "Tank No");
                                int colUrun2 = FindCol2("Ürün", "Urun");
                                int colKapasite2 = FindCol2("Kapasitesi", "Kapasite");
                                int colYakitBrut2 = FindCol2("Yakıt (Brüt lt)", "Yakit (Brut lt)", "Brüt", "Brut");
                                int colYakitNet2 = FindCol2("Yakıt (Net lt)", "Yakit (Net lt)", "Net");
                                int colSehir2 = FindCol2("Şehir", "Sehir");
                                int colIlce2 = FindCol2("İlçe", "Ilce");
                                int colDurumTarihi2 = FindCol2("Durum Tarihi", "Tarih");
                                int colSuSeviye2 = FindCol2("SuSeviyeMM", "SuSeviye", "Su Seviye", "Su Seviyesi");
                                int colSicaklik2 = FindCol2("Sıcaklık", "Sicaklik");
                                int colSuDurum2 = FindCol2("Su Durum", "Su Durumu");
                                int colYakitDurum2 = FindCol2("Yakıt Durum", "Yakit Durum");
                                for (int r = headerRow2 + 1; r <= rowsCount2; r++)
                                {
                                    string istKod = colIstKod2 > 0 ? ws2.Cells[r,colIstKod2].Text?.Trim() ?? "" : "";
                                    string istAdi = colIstAdi2 > 0 ? ws2.Cells[r,colIstAdi2].Text?.Trim() ?? "" : "";
                                    string tankNo = colTankNo2 > 0 ? ws2.Cells[r,colTankNo2].Text?.Trim() ?? "" : "";
                                    string urun = colUrun2 > 0 ? ws2.Cells[r,colUrun2].Text?.Trim() ?? "" : "";
                                    string kapasite = colKapasite2 > 0 ? ws2.Cells[r,colKapasite2].Text?.Trim() ?? "" : "";
                                    string brut = colYakitBrut2 > 0 ? ws2.Cells[r,colYakitBrut2].Text?.Trim() ?? "" : "";
                                    string net = colYakitNet2 > 0 ? ws2.Cells[r,colYakitNet2].Text?.Trim() ?? "" : "";
                                    string sehir = colSehir2 > 0 ? ws2.Cells[r,colSehir2].Text?.Trim() ?? "" : "";
                                    string ilce = colIlce2 > 0 ? ws2.Cells[r,colIlce2].Text?.Trim() ?? "" : "";
                                    string tarih = colDurumTarihi2 > 0 ? ws2.Cells[r,colDurumTarihi2].Text?.Trim() ?? "" : "";
                                    string suSeviye = colSuSeviye2 > 0 ? ws2.Cells[r,colSuSeviye2].Text?.Trim() ?? "" : "";
                                    string sicaklik = colSicaklik2 > 0 ? ws2.Cells[r,colSicaklik2].Text?.Trim() ?? "" : "";
                                    string suDurum = colSuDurum2 > 0 ? ws2.Cells[r,colSuDurum2].Text?.Trim() ?? "" : "";
                                    string yakitDurum = colYakitDurum2 > 0 ? ws2.Cells[r,colYakitDurum2].Text?.Trim() ?? "" : "";
                                    decimal.TryParse(net.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var netVal2);
                                    decimal.TryParse(kapasite.Replace(".", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var kapVal2);
                                    var yuzde2 = kapVal2 > 0 ? Math.Round((netVal2/kapVal2)*100m, 0) : 0m;
                                    altRows.Add(new {
                                        IstasyonKodu = istKod,
                                        IstasyonAdi = istAdi,
                                        TankNo = tankNo,
                                        Urun = urun,
                                        Kapasite = kapasite,
                                        YakitNetLt = net,
                                        YakitBrutLt = brut,
                                        Sehir = sehir,
                                        Ilce = ilce,
                                        DurumTarihi = tarih,
                                        DolulukYuzdesi = yuzde2,
                                        SuSeviyeMM = suSeviye,
                                        Sicaklik = sicaklik,
                                        SuDurum = suDurum,
                                        YakitDurum = yakitDurum
                                    });
                                }
                            }
                            if (altRows.Count > 0)
                            {
                                rows = altRows;
                                break;
                            }
                        }
                        catch { /* geçersiz dosyayı atla */ }
                    }
                }

                return (true, "Tank verileri okundu", "", rows);
            }
            catch (Exception ex)
            {
                return (false, "Tank verisi okunurken hata", ex.Message, new List<object>());
            }
        }

        public async Task<AnalysisSummary> GetAnalysisSummaryAsync()
        {
            var data = await _context.AnalysisData.ToListAsync();
            
            if (!data.Any())
            {
                // Gerçek CSV verilerini yükle
                await LoadRealDataFromCSV();
                data = await _context.AnalysisData.ToListAsync();
            }

            var toplamKayit = data.Count;
            var gecerliKayit = data.Count(x => x.Litre > 0);
            var kucukDoldurumlar = data.Where(x => x.Litre > 0 && x.Litre <= 10).ToList();
            
            var summary = new AnalysisSummary
            {
                ToplamKayit = toplamKayit,
                GecerliKayit = gecerliKayit,
                Toplam010LDoldurum = kucukDoldurumlar.Count,
                ToplamYakitMiktari = kucukDoldurumlar.Sum(x => x.Litre),
                OrtalamaDoldurum = kucukDoldurumlar.Any() ? kucukDoldurumlar.Average(x => x.Litre) : 0,
                EnKucukDoldurum = kucukDoldurumlar.Any() ? kucukDoldurumlar.Min(x => x.Litre) : 0,
                EnBuyukDoldurum = kucukDoldurumlar.Any() ? kucukDoldurumlar.Max(x => x.Litre) : 0,
                IslemYapilanAracSayisi = kucukDoldurumlar.Select(x => x.Plaka).Distinct().Count(),
                IslemYapilanIstasyonSayisi = kucukDoldurumlar.Select(x => x.IstasyonAdi).Distinct().Count(),
                LitreAraliklari = GetLitreAraliklari(kucukDoldurumlar),
                SupheliAraclar = await GetSupheliAraclarAsync(),
                IstasyonAnalizleri = await GetIstasyonAnalizleriAsync()
            };

            return summary;
        }

        public async Task<List<AnalysisData>> GetAnalysisDataAsync()
        {
            return await _context.AnalysisData
                .Where(x => x.Litre > 0 && x.Litre <= 10)
                .OrderByDescending(x => x.SatisBaslangic)
                .ToListAsync();
        }

        public async Task<List<SupheliArac>> GetSupheliAraclarAsync()
        {
            var data = await _context.AnalysisData
                .Where(x => x.Litre > 0 && x.Litre <= 10)
                .ToListAsync();

            var supheliAraclar = new List<SupheliArac>();

            foreach (var plaka in data.Select(x => x.Plaka).Distinct())
            {
                var aracData = data.Where(x => x.Plaka == plaka).ToList();
                
                if (aracData.Count >= 2)
                {
                    var supheliDurumlar = new List<string>();
                    
                    // Aynı gün birden fazla doldurum kontrolü
                    var gunlukGruplar = aracData.GroupBy(x => x.SatisBaslangic.Date).ToList();
                    foreach (var gun in gunlukGruplar)
                    {
                        if (gun.Count() >= 2)
                        {
                            supheliDurumlar.Add($"Aynı gün {gun.Count()} doldurum");
                        }
                    }

                    // Düşük ortalama kontrolü
                    var ortalama = aracData.Average(x => x.Litre);
                    if (ortalama < 3)
                    {
                        supheliDurumlar.Add($"Düşük ortalama ({ortalama:F2}L)");
                    }

                    if (supheliDurumlar.Any())
                    {
                        supheliAraclar.Add(new SupheliArac
                        {
                            Plaka = plaka,
                            FiloAdi = aracData.First().FiloAdi,
                            ToplamDoldurum = aracData.Count,
                            ToplamLitre = aracData.Sum(x => x.Litre),
                            Ortalama = ortalama,
                            SupheliDurumlar = supheliDurumlar
                        });
                    }
                }
            }

            return supheliAraclar.OrderByDescending(x => x.SupheliDurumlar.Count).ToList();
        }

        public async Task<List<IstasyonAnalizi>> GetIstasyonAnalizleriAsync()
        {
            var data = await _context.AnalysisData
                .Where(x => x.Litre > 0 && x.Litre <= 10)
                .ToListAsync();

            return data.GroupBy(x => x.IstasyonAdi)
                .Select(g => new IstasyonAnalizi
                {
                    IstasyonAdi = g.Key,
                    DoldurumSayisi = g.Count(),
                    ToplamLitre = g.Sum(x => x.Litre)
                })
                .OrderByDescending(x => x.DoldurumSayisi)
                .ToList();
        }

        private List<LitreAraligi> GetLitreAraliklari(List<AnalysisData> data)
        {
            var araliklar = new List<LitreAraligi>
            {
                new() { Aralik = "0-1L", DoldurumSayisi = data.Count(x => x.Litre > 0 && x.Litre <= 1) },
                new() { Aralik = "1-2L", DoldurumSayisi = data.Count(x => x.Litre > 1 && x.Litre <= 2) },
                new() { Aralik = "2-5L", DoldurumSayisi = data.Count(x => x.Litre > 2 && x.Litre <= 5) },
                new() { Aralik = "5-10L", DoldurumSayisi = data.Count(x => x.Litre > 5 && x.Litre <= 10) }
            };

            var toplam = data.Count;
            foreach (var aralik in araliklar)
            {
                aralik.Yuzde = toplam > 0 ? (decimal)aralik.DoldurumSayisi / toplam * 100 : 0;
            }

            return araliklar;
        }

        private async Task LoadRealDataFromCSV()
        {
            var csvPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "data", "satis", "istasyon-satis", "mayis_haziran_temmuz_satis-raporu.csv");
            
            if (!File.Exists(csvPath))
            {
                // Dosya yoksa hata fırlatma; özet uç noktası 500 vermesin
                Console.WriteLine($"CSV dosyası bulunamadı: {csvPath}. Varsayılan boş veri ile devam edilecek.");
                return;
            }

            var lines = await File.ReadAllLinesAsync(csvPath);
            var data = new List<AnalysisData>();

            // İlk satır başlık, atla
            for (int i = 1; i < lines.Length; i++)
            {
                var line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                var columns = line.Split(';');
                if (columns.Length < 16) continue;

                try
                {
                    // Litre değerini parse et
                    if (!decimal.TryParse(columns[14].Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var litre))
                        continue;

                    // Sadece 0-10L arası doldurumları al
                    if (litre <= 0 || litre > 10) continue;

                    // Tarih parse et
                    if (!DateTime.TryParseExact(columns[4], "dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var satisBaslangic))
                        continue;

                    if (!DateTime.TryParseExact(columns[5], "dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var satisBitis))
                        continue;

                    // Tutar parse et
                    decimal.TryParse(columns[15].Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var tutar);

                    var analysisData = new AnalysisData
                    {
                        Plaka = columns[11]?.Trim() ?? "",
                        FiloAdi = columns[24]?.Trim() ?? "",
                        IstasyonAdi = columns[9]?.Trim() ?? "",
                        SatisBaslangic = satisBaslangic,
                        SatisBitis = satisBitis,
                        Litre = litre,
                        Tutar = tutar,
                        YakıtTipi = columns[12]?.Trim() ?? "",
                        AnalizTarihi = "31.07.2025"
                    };

                    data.Add(analysisData);
                }
                catch (Exception ex)
                {
                    // Hatalı satırları atla
                    continue;
                }
            }

            _context.AnalysisData.AddRange(data);
            await _context.SaveChangesAsync();
        }

        public async Task<(bool success, string message, List<object> data)> GetExcelDataAsync()
        {
            try
            {
                // Excel dosyasının yolunu belirle
                var excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "0-10LMHTanaliz", "yakit_analiz_renkli.xlsx");
                
                if (!File.Exists(excelPath))
                {
                    // Alternatif yol dene
                    excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "0-10LMHTanaliz", "yakit_analiz_renkli.xlsx");
                    
                    if (!File.Exists(excelPath))
                    {
                        return (false, $"Excel dosyası bulunamadı. Aranan yol: {excelPath}", new List<object>());
                    }
                }

                var excelData = new List<object>();
                
                // EPPlus lisansını ayarla
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage(new FileInfo(excelPath)))
                {
                    // "Detaylı_Veri" sheet'ini al
                    var worksheet = package.Workbook.Worksheets["Detaylı_Veri"];
                    if (worksheet == null)
                    {
                        return (false, "Excel dosyasında 'Detaylı_Veri' worksheet bulunamadı.", new List<object>());
                    }

                    var rowCount = worksheet.Dimension?.Rows ?? 0;
                    var colCount = worksheet.Dimension?.Columns ?? 0;

                    Console.WriteLine($"Excel dosyası: {rowCount} satır, {colCount} sütun");

                    // İlk satır başlık, 2. satırdan başla
                    for (int row = 2; row <= rowCount; row++)
                    {
                        try
                        {
                            // Excel dosyasındaki gerçek sütun yapısına göre ayarla
                            var tarih = worksheet.Cells[row, 1].Value?.ToString() ?? "";
                            var gunIciSira = worksheet.Cells[row, 2].Value?.ToString() ?? "";
                            var saat = worksheet.Cells[row, 3].Value?.ToString() ?? "";
                            var dakika = worksheet.Cells[row, 4].Value?.ToString() ?? "";
                            var saniye = worksheet.Cells[row, 5].Value?.ToString() ?? "";
                            var satisBaslangic = worksheet.Cells[row, 6].Value?.ToString() ?? "";
                            var satisBitis = worksheet.Cells[row, 7].Value?.ToString() ?? "";
                            var plaka = worksheet.Cells[row, 8].Value?.ToString() ?? "";
                            var litre = worksheet.Cells[row, 9].Value?.ToString() ?? "";
                            var tutar = worksheet.Cells[row, 10].Value?.ToString() ?? "";
                            var istasyonAdi = worksheet.Cells[row, 11].Value?.ToString() ?? "";
                            var filoAdi = worksheet.Cells[row, 12].Value?.ToString() ?? "";
                            var pompaAdi = worksheet.Cells[row, 13].Value?.ToString() ?? ""; // Pompacı Adı sütunu

                            // Debug: İlk birkaç satırı yazdır
                            if (row <= 10)
                            {
                                Console.WriteLine($"Satır {row}: Tarih={tarih}, Plaka={plaka}, Litre={litre}, Tutar={tutar}");
                            }

                            // Boş satırları atla - sadece plaka ve litre boşsa
                            if (string.IsNullOrWhiteSpace(plaka) && string.IsNullOrWhiteSpace(litre))
                                continue;

                            // Litre değerini parse et
                            if (!decimal.TryParse(litre, NumberStyles.Any, CultureInfo.InvariantCulture, out var litreValue))
                                continue;

                            // Sadece geçerli litre değerleri olan satırları al
                            if (litreValue <= 0) continue;

                            // Tutar değerini parse et (TL sembolünü kaldır)
                            var temizTutar = tutar?.Replace("₺", "").Replace("TL", "").Trim() ?? "";
                            decimal.TryParse(temizTutar, NumberStyles.Any, CultureInfo.InvariantCulture, out var tutarValue);

                            // Tarih formatını temizle (sadece gün/ay/yıl)
                            var temizTarih = tarih;
                            if (!string.IsNullOrWhiteSpace(tarih))
                            {
                                if (tarih.Contains("(Toplam:"))
                                {
                                    temizTarih = tarih.Split('(')[0].Trim();
                                }
                                // Tarihi DateTime'a çevirip dd.MM.yyyy olarak yaz
                                DateTime dtOnly;
                                if (DateTime.TryParse(temizTarih, out dtOnly) ||
                                    DateTime.TryParseExact(temizTarih, new []{"dd.MM.yyyy HH:mm:ss","dd.MM.yyyy HH:mm","dd.MM.yyyy","d.M.yyyy","d.M.yyyy HH:mm:ss","d.M.yyyy HH:mm"},
                                        System.Globalization.CultureInfo.GetCultureInfo("tr-TR"), System.Globalization.DateTimeStyles.None, out dtOnly))
                                {
                                    temizTarih = dtOnly.ToString("dd.MM.yyyy");
                                }
                                else
                                {
                                    // Son çare boşluk öncesini al (örn. "01.05.2025 20:59:54" -> "01.05.2025")
                                    var idx = temizTarih.IndexOf(' ');
                                    if (idx > 0) temizTarih = temizTarih.Substring(0, idx);
                                    if (temizTarih.Length > 10) temizTarih = temizTarih.Substring(0, 10);
                                }
                            }

                            var excelRow = new
                            {
                                Tarih = temizTarih,
                                GunIciSira = int.TryParse(gunIciSira, out var gis) ? gis : 1,
                                Saat = int.TryParse(saat, out var s) ? s : 0,
                                Dakika = int.TryParse(dakika, out var d) ? d : 0,
                                Saniye = int.TryParse(saniye, out var sn) ? sn : 0,
                                SatisBaslangic = satisBaslangic,
                                SatisBitis = satisBitis,
                                Plaka = plaka?.Trim() ?? "",
                                Litre = litreValue,
                                Tutar = tutarValue,
                                IstasyonAdi = istasyonAdi?.Trim() ?? "",
                                FiloAdi = filoAdi?.Trim() ?? "",
                                PompaAdi = pompaAdi?.Trim() ?? ""
                            };

                        excelData.Add(excelRow);
                    }
                    catch (Exception ex)
                    {
                        // Hatalı satırları atla
                        Console.WriteLine($"Satır {row} işlenirken hata: {ex.Message}");
                        continue;
                    }
                }
            }

            Console.WriteLine($"Toplam {excelData.Count} geçerli kayıt bulundu.");
            return (true, "Excel verisi başarıyla yüklendi", excelData);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Excel verisi yüklenirken hata: {ex.Message}");
            return (false, $"Excel verisi yüklenirken hata oluştu: {ex.Message}", new List<object>());
        }
        }

        public async Task<byte[]> GenerateExcelFileAsync(List<object> data)
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
            
            using (var package = new ExcelPackage())
            {
                var worksheet = package.Workbook.Worksheets.Add("Yakıt Analiz 0-10L");
                
                // Başlıkları ekle
                worksheet.Cells[1, 1].Value = "Tarih";
                worksheet.Cells[1, 2].Value = "Gün İçi Sıra";
                worksheet.Cells[1, 3].Value = "Saat";
                worksheet.Cells[1, 4].Value = "Dakika";
                worksheet.Cells[1, 5].Value = "Saniye";
                worksheet.Cells[1, 6].Value = "Satış Başlangıç";
                worksheet.Cells[1, 7].Value = "Satış Bitiş";
                worksheet.Cells[1, 8].Value = "Plaka";
                worksheet.Cells[1, 9].Value = "Litre";
                worksheet.Cells[1, 10].Value = "Tutar";
                worksheet.Cells[1, 11].Value = "İstasyon Adı";
                worksheet.Cells[1, 12].Value = "Filo Adı";
                worksheet.Cells[1, 13].Value = "Pompa Adı";

                // Başlık stilini ayarla
                using (var range = worksheet.Cells[1, 1, 1, 13])
                {
                    range.Style.Font.Bold = true;
                    range.Style.Fill.PatternType = OfficeOpenXml.Style.ExcelFillStyle.Solid;
                    range.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.LightBlue);
                }

                // Verileri ekle
                for (int i = 0; i < data.Count; i++)
                {
                    var row = data[i];
                    var rowIndex = i + 2;
                    
                    worksheet.Cells[rowIndex, 1].Value = GetPropertyValue(row, "Tarih");
                    worksheet.Cells[rowIndex, 2].Value = GetPropertyValue(row, "GunIciSira");
                    worksheet.Cells[rowIndex, 3].Value = GetPropertyValue(row, "Saat");
                    worksheet.Cells[rowIndex, 4].Value = GetPropertyValue(row, "Dakika");
                    worksheet.Cells[rowIndex, 5].Value = GetPropertyValue(row, "Saniye");
                    worksheet.Cells[rowIndex, 6].Value = GetPropertyValue(row, "SatisBaslangic");
                    worksheet.Cells[rowIndex, 7].Value = GetPropertyValue(row, "SatisBitis");
                    worksheet.Cells[rowIndex, 8].Value = GetPropertyValue(row, "Plaka");
                    worksheet.Cells[rowIndex, 9].Value = GetPropertyValue(row, "Litre");
                    worksheet.Cells[rowIndex, 10].Value = GetPropertyValue(row, "Tutar");
                    worksheet.Cells[rowIndex, 11].Value = GetPropertyValue(row, "IstasyonAdi");
                    worksheet.Cells[rowIndex, 12].Value = GetPropertyValue(row, "FiloAdi");
                    worksheet.Cells[rowIndex, 13].Value = GetPropertyValue(row, "PompaAdi");
                }

                // Sütun genişliklerini ayarla
                worksheet.Cells.AutoFitColumns();

                return await package.GetAsByteArrayAsync();
            }
        }

        public async Task<string> GenerateCsvContentAsync(List<object> data)
        {
            var csv = new System.Text.StringBuilder();
            
            // Başlıkları ekle
            csv.AppendLine("Tarih,Gün İçi Sıra,Saat,Dakika,Saniye,Satış Başlangıç,Satış Bitiş,Plaka,Litre,Tutar,İstasyon Adı,Filo Adı,Pompa Adı");
            
            // Verileri ekle
            foreach (var row in data)
            {
                csv.AppendLine($"{GetPropertyValue(row, "Tarih")}," +
                              $"{GetPropertyValue(row, "GunIciSira")}," +
                              $"{GetPropertyValue(row, "Saat")}," +
                              $"{GetPropertyValue(row, "Dakika")}," +
                              $"{GetPropertyValue(row, "Saniye")}," +
                              $"{GetPropertyValue(row, "SatisBaslangic")}," +
                              $"{GetPropertyValue(row, "SatisBitis")}," +
                              $"{GetPropertyValue(row, "Plaka")}," +
                              $"{GetPropertyValue(row, "Litre")}," +
                              $"{GetPropertyValue(row, "Tutar")}," +
                              $"{GetPropertyValue(row, "IstasyonAdi")}," +
                              $"{GetPropertyValue(row, "FiloAdi")}," +
                              $"{GetPropertyValue(row, "PompaAdi")}");
            }
            
            return csv.ToString();
        }

        private object GetPropertyValue(object obj, string propertyName)
        {
            try
            {
                var property = obj.GetType().GetProperty(propertyName);
                return property?.GetValue(obj) ?? "";
            }
            catch
            {
                return "";
            }
        }

        public async Task<string> GetReportContentAsync()
        {
            var reportPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "0-10LMHTanaliz", "ANALIZ_OZETI.md");
            
            if (!File.Exists(reportPath))
            {
                // Alternatif yol dene
                reportPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "0-10LMHTanaliz", "ANALIZ_OZETI.md");
                
                if (!File.Exists(reportPath))
                {
                    throw new FileNotFoundException($"Rapor dosyası bulunamadı. Aranan yol: {reportPath}");
                }
            }

            return await File.ReadAllTextAsync(reportPath);
        }
    }
} 