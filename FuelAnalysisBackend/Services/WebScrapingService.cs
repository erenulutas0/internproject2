using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using Microsoft.Extensions.Logging;
using System.Net;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using System.IO;

namespace FuelAnalysisBackend.Services
{
    public interface IWebScrapingService
    {
        Task<(bool success, string message, string data)> ScrapeFiloSatisDataAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string data)> ScrapeMukerrerReportAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string data)> ScrapeAracSatisReportAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string data)> ScrapeIstasyonSatisReportAsync(DateTime startDate, DateTime endDate);
        Task<(bool success, string message, string data)> ScrapeTankStatusReportAsync();
    }

    public class WebScrapingService : IWebScrapingService
    {
        private readonly ILogger<WebScrapingService> _logger;
        private readonly HttpClient _httpClient;
        private readonly HttpClientHandler _httpClientHandler;
        private readonly CookieContainer _cookieContainer;
        private const string BASE_URL = "http://159.146.21.50:30004/POL/FiloModulu/FiloRaporlari/FiloSatis.aspx";
        private const string MUKERRER_URL = "http://159.146.21.50:30004/POL/FiloModulu/FiloRaporlari/AracGunlukMukerrerSatis.aspx";
        private const string ARAC_SATIS_URL = "http://159.146.21.50:30004/POL/FiloModulu/FiloRaporlari/AracSatis.aspx";
        private const string LOGIN_URL = "http://159.146.21.50:30004/POL/login.aspx";
        private const string MAIN_URL = "http://159.146.21.50:30004/POL/";
        private const string ISTASYON_SATIS_URL = "http://159.146.21.50:30004/POL/OtomasyonModulu/IstasyonRaporlari/IstasyonSatis.aspx";
        private const string TANK_STATUS_URL = "http://159.146.21.50:30004/POL/OtomasyonModulu/TankRaporlari/SonTankDurum.aspx";

        public WebScrapingService(ILogger<WebScrapingService> logger, HttpClient httpClient)
        {
            _logger = logger;
            
            // Cookie yönetimi için handler oluştur
            _cookieContainer = new CookieContainer();
            _httpClientHandler = new HttpClientHandler
            {
                UseCookies = true,
                CookieContainer = _cookieContainer,
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
            };
            
            // Yeni HttpClient oluştur (handler ile)
            _httpClient = new HttpClient(_httpClientHandler);
            
            // Browser headers ekle
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
            _httpClient.DefaultRequestHeaders.Add("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.7");
            _httpClient.DefaultRequestHeaders.Add("Accept-Language", "tr-TR,tr;q=0.9,en;q=0.8");
            _httpClient.DefaultRequestHeaders.Add("Accept-Encoding", "gzip, deflate");
            _httpClient.DefaultRequestHeaders.Add("Connection", "keep-alive");
            _httpClient.DefaultRequestHeaders.Add("Upgrade-Insecure-Requests", "1");
            _httpClient.DefaultRequestHeaders.Add("Sec-Fetch-Dest", "document");
            _httpClient.DefaultRequestHeaders.Add("Sec-Fetch-Mode", "navigate");
            _httpClient.DefaultRequestHeaders.Add("Sec-Fetch-Site", "none");
            _httpClient.DefaultRequestHeaders.Add("Sec-Fetch-User", "?1");
            _httpClient.DefaultRequestHeaders.Add("Cache-Control", "max-age=0");
            
            // PetechLangCookie ekle
            _cookieContainer.Add(new Uri("http://159.146.21.50:30004"), new System.Net.Cookie("PetechLangCookie", "tr-tr"));
        }

        public async Task<(bool success, string message, string data)> ScrapeFiloSatisDataAsync(DateTime startDate, DateTime endDate)
        {
            try
            {
                _logger.LogInformation($"Filo Satış verisi çekiliyor: {startDate:dd.MM.yyyy} - {endDate:dd.MM.yyyy}");

                // Tek browser instance ile hem login hem veri çekme yap
                return await ScrapeWithSelenium(startDate, endDate, BASE_URL, "filo_satis");
            }
            catch (Exception mainEx)
            {
                _logger.LogError(mainEx, "Web scraping sırasında hata oluştu");
                return (false, $"Hata: {mainEx.Message}", "");
            }
        }

        public async Task<(bool success, string message, string data)> ScrapeMukerrerReportAsync(DateTime startDate, DateTime endDate)
        {
            try
            {
                _logger.LogInformation($"Araç Günlük Mükerrer verisi çekiliyor: {startDate:dd.MM.yyyy} - {endDate:dd.MM.yyyy}");
                return await ScrapeWithSelenium(startDate, endDate, MUKERRER_URL, "mukerrer");
            }
            catch (Exception mainEx)
            {
                _logger.LogError(mainEx, "Mükerrer scraping sırasında hata oluştu");
                return (false, $"Hata: {mainEx.Message}", "");
            }
        }

        public async Task<(bool success, string message, string data)> ScrapeAracSatisReportAsync(DateTime startDate, DateTime endDate)
        {
            try
            {
                _logger.LogInformation($"Araç Satış raporu çekiliyor: {startDate:dd.MM.yyyy} - {endDate:dd.MM.yyyy}");
                return await ScrapeWithSelenium(startDate, endDate, ARAC_SATIS_URL, "arac_satis");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Araç Satış scraping sırasında hata oluştu");
                return (false, $"Hata: {ex.Message}", "");
            }
        }

        public async Task<(bool success, string message, string data)> ScrapeIstasyonSatisReportAsync(DateTime startDate, DateTime endDate)
        {
            try
            {
                _logger.LogInformation($"İstasyon Satış raporu çekiliyor: {startDate:dd.MM.yyyy} - {endDate:dd.MM.yyyy}");
                return await ScrapeWithSelenium(startDate, endDate, ISTASYON_SATIS_URL, "istasyon_satis");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "İstasyon Satış scraping sırasında hata oluştu");
                return (false, $"Hata: {ex.Message}", "");
            }
        }

        public async Task<(bool success, string message, string data)> ScrapeTankStatusReportAsync()
        {
            IWebDriver driver = null;
            try
            {
                _logger.LogInformation("Tank Son Durum raporu başlatılıyor (günün tarihi, varsayılan filtreler)");

                // 1) Chrome seçenekleri (indirilecek klasörler vb.)
                var options = new ChromeOptions();
                options.PageLoadStrategy = PageLoadStrategy.Eager;
                // options.AddArgument("--headless"); // Görsel olarak görmek isterseniz kapalı bırakın
                options.AddArgument("--no-sandbox");
                options.AddArgument("--disable-dev-shm-usage");
                options.AddArgument("--disable-gpu");
                options.AddArgument("--window-size=1920,1080");
                options.AddArgument("--user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                options.AddArgument("--disable-blink-features=AutomationControlled");
                options.AddExcludedArgument("enable-automation");
                options.AddAdditionalOption("useAutomationExtension", false);

                var downloadPath = Path.Combine(Directory.GetCurrentDirectory(), "Data", "Downloads");
                Directory.CreateDirectory(downloadPath);
                // İndirme/safebrowsing ayarları (güvenli olmayan indirme uyarılarını kapat)
                options.AddUserProfilePreference("download.default_directory", downloadPath);
                options.AddUserProfilePreference("download.prompt_for_download", false);
                options.AddUserProfilePreference("download.directory_upgrade", true);
                options.AddUserProfilePreference("profile.default_content_setting_values.automatic_downloads", 1);
                options.AddUserProfilePreference("download_restrictions", 0);
                options.AddUserProfilePreference("safebrowsing.enabled", true);
                options.AddUserProfilePreference("safebrowsing.disable_download_protection", true);

                driver = new ChromeDriver(options);
                try
                {
                    // CDP ile indirmelere izin ver (Chrome 77+)
                    var cdpParams = new Dictionary<string, object> {
                        { "behavior", "allow" },
                        { "downloadPath", downloadPath }
                    };
                    (driver as ChromeDriver)?.ExecuteCdpCommand("Page.setDownloadBehavior", cdpParams);
                }
                catch { }
                driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(20);
                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(45));

                // 2) Login
                _logger.LogInformation("Login sayfasına gidiliyor...");
                driver.Navigate().GoToUrl(LOGIN_URL);
                wait.Until(d => { try { var s = ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState"); return s?.ToString()=="interactive"||s?.ToString()=="complete"; } catch { return false; } });
                await Task.Delay(1200);

                try
                {
                    var quickLogin = @"
                        (function(){
                          var u = document.querySelector('[name=""kadi""],#username,[name=""ctl00$Robin""]');
                          var p = document.querySelector('[name=""sifre""],#password,[name=""ctl00$Robin""]');
                          var btn = document.querySelector('[name=""GirisEk""],#btnLogin,input[type=""submit""]');
                          if(u && p){ u.value='test'; p.value='test3434'; if(btn){ btn.click(); return 'clicked'; } return 'filled'; }
                          return 'notfound';
                        })();
                    ";
                    var quickResult = ((IJavaScriptExecutor)driver).ExecuteScript(quickLogin)?.ToString() ?? "null";
                    _logger.LogInformation($"Hızlı JS login sonucu: {quickResult}");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Hızlı login denemesi hata: {ex.Message}");
                }

                var deadline = DateTime.Now.AddSeconds(12);
                while (DateTime.Now < deadline)
                {
                    if (!driver.Url.Contains("login.aspx")) break; await Task.Delay(300);
                }
                if (driver.Url.Contains("login.aspx"))
                {
                    _logger.LogInformation("Alternatif manuel login deneniyor...");
                    try
                    {
                        var user = wait.Until(d => d.FindElements(By.CssSelector("input[type='text']")).FirstOrDefault(e => e.Displayed && e.Enabled));
                        var pass = driver.FindElements(By.CssSelector("input[type='password']")).FirstOrDefault(e => e.Displayed && e.Enabled);
                        var btn = driver.FindElements(By.CssSelector("input[type='submit'],button[type='submit']")).FirstOrDefault(e => e.Displayed && e.Enabled);
                        if (user != null && pass != null && btn != null)
                        {
                            user.Clear(); user.SendKeys("test");
                            pass.Clear(); pass.SendKeys("test3434");
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", btn);
                        }
                    } catch { }
                    await Task.Delay(2000);
                }

                if (driver.Url.Contains("login.aspx"))
                    return (false, "Login başarısız", "");

                // 3) Hedef sayfa (tank)
                driver.Navigate().GoToUrl(TANK_STATUS_URL);
                wait.Until(d => { try { var s = ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState"); return s?.ToString()=="interactive"||s?.ToString()=="complete"; } catch { return false; } });
                await Task.Delay(1500);

                // Ürünlerde 'Tümü' işaretle (sayfa bazı doğrulamalar isteyebilir)
                try
                {
                    var urunTumCheck = driver.FindElements(By.XPath("//label[contains(., 'Tümü')]/preceding::input[1]"))
                                             .FirstOrDefault() ?? driver.FindElements(By.XPath("//input[@type='checkbox' and contains(@name,'Urun') or contains(@id,'Urun')]")).FirstOrDefault();
                    if (urunTumCheck != null && !urunTumCheck.Selected)
                    {
                        ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", urunTumCheck);
                        _logger.LogInformation("Ürünler -> Tümü işaretlendi");
                        await Task.Delay(300);
                    }
                }
                catch (Exception ex) { _logger.LogWarning($"Ürünler Tümü seçimi atlandı: {ex.Message}"); }

                // 4) 3. export ikonunu seç ve Raporla (Raporla butonuna göre aynı satırdaki 3. ikon)
                try
                {
                    var selectThirdIconScript = @"
                        (function(){
                          var btn = document.querySelector('input[value=""Raporla""], input[name=""ctl00$CPH$AsisButton1$AsisButton1_innerButton""]');
                          if(!btn){ return 'report-btn-not-found'; }
                          var b = btn.getBoundingClientRect();
                          var imgs = Array.from(document.querySelectorAll('img'))
                            .filter(function(img){
                               var r = img.getBoundingClientRect();
                               var sameRow = Math.abs(r.top - b.top) < 60; // aynı satır
                               var leftOf = r.left < b.left;               // butonun solunda
                               return sameRow && leftOf && r.width > 20 && r.height > 20;
                            })
                            .sort(function(a,b2){ return a.getBoundingClientRect().left - b2.getBoundingClientRect().left;});
                          if(imgs.length >= 3){ imgs[2].click(); return 'clicked-third'; }
                          // Excel ipucuna göre dene
                          var excelImgs = imgs.filter(function(img){
                             var src = img.getAttribute('src')||''; var alt = img.getAttribute('alt')||''; var title = img.getAttribute('title')||'';
                             src = src.toLowerCase(); alt = alt.toLowerCase(); title = title.toLowerCase();
                             return src.indexOf('excel')>=0 || src.indexOf('xls')>=0 || alt.indexOf('excel')>=0 || title.indexOf('excel')>=0;
                          });
                          if(excelImgs.length){ (excelImgs[ Math.min(2, excelImgs.length-1) ]).click(); return 'clicked-excel'; }
                          return 'icons-not-found';
                        })();";
                    var resIcon = (string?)((IJavaScriptExecutor)driver).ExecuteScript(selectThirdIconScript) ?? string.Empty;
                    _logger.LogInformation($"3. ikon seçme sonucu: {resIcon}");
                    await Task.Delay(400);
                }
                catch (Exception ex) { _logger.LogWarning($"Excel 3. ikon seçimi hatası: {ex.Message}"); }

                try
                {
                    // Raporla'yı bulmadan önce, seçili ikinci/üçüncü ikon radyo ise ona tıkla
                    var radios2 = driver.FindElements(By.CssSelector("input[type='radio'][name='icon-input']"));
                    if (radios2.Count >= 3)
                    {
                        ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].checked = false;", radios2[0]);
                        ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", radios2[2]);
                        await Task.Delay(200);
                    }

                    var reportButton = driver.FindElements(By.XPath("//input[@value='Raporla']")).FirstOrDefault()
                                       ?? driver.FindElements(By.CssSelector("input[name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']")).FirstOrDefault();
                    if (reportButton != null)
                    {
                        ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", reportButton);
                        _logger.LogInformation("Raporla tıklandı");
                        await Task.Delay(8000);
                    }
                }
                catch (Exception ex) { _logger.LogWarning($"Raporla tıklama hatası: {ex.Message}"); }

                // 5) İndirilen dosyayı taşı
                var scrapedDir = Path.Combine(Directory.GetCurrentDirectory(), "Data", "ScrapedFiles");
                Directory.CreateDirectory(scrapedDir);

                string? found = null;
                var watchDeadline = DateTime.Now.AddSeconds(20);
                while (DateTime.Now < watchDeadline)
                {
                    var file = Directory.GetFiles(downloadPath)
                        .Where(f => f.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".xls", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(f => File.GetLastWriteTime(f))
                        .FirstOrDefault();
                    if (!string.IsNullOrEmpty(file)) { found = file; break; }
                    await Task.Delay(1000);
                }

                if (string.IsNullOrEmpty(found))
                    return (false, "Dosya indirilemedi", "");

                var ext = Path.GetExtension(found);
                if (string.Equals(ext, ".crdownload", StringComparison.OrdinalIgnoreCase))
                {
                    // İndirme tamamlanmasını bekle: dosya boyutu sabitlenene kadar ve mümkünse .xlsx'e yeniden adlandır
                    var maybeXlsx = Path.ChangeExtension(found, ".xlsx");
                    long lastSize = -1; int stableCount = 0; var waitFinishDeadline = DateTime.Now.AddSeconds(30);
                    while (DateTime.Now < waitFinishDeadline)
                    {
                        try
                        {
                            var fi = new FileInfo(found);
                            if (fi.Exists)
                            {
                                if (fi.Length == lastSize) stableCount++; else { stableCount = 0; lastSize = fi.Length; }
                                if (stableCount >= 3) // 3 sn boyunca değişmediyse tamamlandı say
                                {
                                    try { File.Move(found, maybeXlsx, true); found = maybeXlsx; break; } catch { }
                                }
                            }
                        } catch { }
                        if (File.Exists(maybeXlsx)) { found = maybeXlsx; break; }
                        await Task.Delay(1000);
                    }
                }

                var outName = $"tank_son_durum_{DateTime.Now:yyyyMMdd_HHmmss}{Path.GetExtension(found)}";
                var dest = Path.Combine(scrapedDir, outName);
                try { File.Copy(found, dest, true); } catch { }

                return (true, "Tank Son Durum dosyası indirildi", outName);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Tank Son Durum scraping sırasında hata oluştu");
                return (false, $"Hata: {ex.Message}", "");
            }
            finally
            {
                try { driver?.Quit(); driver?.Dispose(); } catch { }
            }
        }

        private async Task<(bool success, string message, string data)> ScrapeWithSelenium(DateTime startDate, DateTime endDate, string targetUrl, string outputPrefix)
        {
            IWebDriver driver = null;
            try
            {
                _logger.LogInformation("Selenium ile veri çekme başlatılıyor...");
                
                // Chrome options - caching ve performans ayarları
                var options = new ChromeOptions();
                options.PageLoadStrategy = PageLoadStrategy.Eager;
                // options.AddArgument("--headless"); // Headless modu geçici olarak kapat
                options.AddArgument("--no-sandbox");
                options.AddArgument("--disable-dev-shm-usage");
                options.AddArgument("--disable-gpu");
                options.AddArgument("--window-size=1920,1080");
                options.AddArgument("--user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                options.AddArgument("--disable-blink-features=AutomationControlled");
                options.AddExcludedArgument("enable-automation");
                options.AddAdditionalOption("useAutomationExtension", false);
                
                // Caching/asset yüklerini azalt
                options.AddArgument("--disable-application-cache");
                options.AddArgument("--disable-cache");
                options.AddArgument("--disable-offline-load-stale-cache");
                options.AddArgument("--disk-cache-size=0");
                options.AddArgument("--media-cache-size=0");
                options.AddArgument("--disable-background-timer-throttling");
                options.AddArgument("--disable-backgrounding-occluded-windows");
                options.AddArgument("--disable-renderer-backgrounding");
                options.AddArgument("--disable-features=TranslateUI");
                options.AddArgument("--disable-ipc-flooding-protection");
                
                // İndirme ayarları
                var downloadPath = Path.Combine(Directory.GetCurrentDirectory(), "Data", "Downloads");
                if (!Directory.Exists(downloadPath))
                {
                    Directory.CreateDirectory(downloadPath);
                }
                
                options.AddUserProfilePreference("download.default_directory", downloadPath);
                options.AddUserProfilePreference("download.prompt_for_download", false);
                options.AddUserProfilePreference("download.directory_upgrade", true);
                options.AddUserProfilePreference("safebrowsing.enabled", false);
                options.AddUserProfilePreference("safebrowsing.disable_download_protection", true);
                options.AddUserProfilePreference("profile.default_content_setting_values.automatic_downloads", 1);
                options.AddUserProfilePreference("download_restrictions", 0);
                
                // Popup'ları otomatik kapat
                options.AddUserProfilePreference("profile.default_content_setting_values.notifications", 2);
                options.AddUserProfilePreference("profile.password_manager_enabled", false);
                options.AddUserProfilePreference("credentials_enable_service", false);
                options.AddUserProfilePreference("profile.default_content_settings.popups", 0);
                
                driver = new ChromeDriver(options);
                driver.Manage().Timeouts().PageLoad = TimeSpan.FromSeconds(20);
                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(45));
                
                // CDP ile indirmeleri açıkça izin ver ve yol tanımla
                try
                {
                    var cdpParams = new Dictionary<string, object>
                    {
                        { "behavior", "allow" },
                        { "downloadPath", Path.Combine(Directory.GetCurrentDirectory(), "Data", "Downloads") }
                    };
                    var cd = driver as ChromeDriver;
                    cd?.ExecuteCdpCommand("Page.setDownloadBehavior", cdpParams);
                    _logger.LogInformation("CDP download behavior allow ayarlandı");
                }
                catch (Exception cdpEx)
                {
                    _logger.LogWarning($"CDP download ayarlanamadı: {cdpEx.Message}");
                }
                
                _logger.LogInformation("Chrome browser başlatıldı. Login yapılıyor...");
                
                // Önce login yap
                _logger.LogInformation("Login sayfasına gidiliyor...");
                driver.Navigate().GoToUrl(LOGIN_URL);
                wait.Until(d => { try { var s = ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState"); return s?.ToString()=="interactive"||s?.ToString()=="complete"; } catch { return false; } });
                await Task.Delay(1500);
                
                // Sayfa kaynağını logla
                var pageSource = driver.PageSource;
                _logger.LogInformation($"Login sayfası kaynağı (ilk 2000 karakter): {pageSource.Substring(0, Math.Min(2000, pageSource.Length))}");
                
                // Tüm input alanlarını bul ve logla
                var allInputs = driver.FindElements(By.TagName("input"));
                _logger.LogInformation($"Login sayfasında {allInputs.Count} adet input alanı bulundu");
                
                foreach (var input in allInputs)
                {
                    try
                    {
                        var name = input.GetAttribute("name");
                        var id = input.GetAttribute("id");
                        var type = input.GetAttribute("type");
                        var placeholder = input.GetAttribute("placeholder");
                        _logger.LogInformation($"Input: name='{name}', id='{id}', type='{type}', placeholder='{placeholder}'");
                    }
                    catch { }
                }
                
                // Hızlı JS login (birden çok alan adına uyumlu)
                try
                {
                    var quickLogin = @"
                        (function(){
                          var u = document.querySelector('[name=""kadi""],#username,[name=""ctl00$Robin""]');
                          var p = document.querySelector('[name=""sifre""],#password,[name=""ctl00$Robin""]');
                          var btn = document.querySelector('[name=""GirisEk""],#btnLogin,input[type=""submit""]');
                          if(u && p){ u.value='test'; p.value='test3434'; if(btn){ btn.click(); return 'clicked'; } return 'filled'; }
                          return 'notfound';
                        })();
                    ";
                    var quickResult = ((IJavaScriptExecutor)driver).ExecuteScript(quickLogin)?.ToString() ?? "null";
                    _logger.LogInformation($"Hızlı JS login sonucu: {quickResult}");

                    // Kısa süre URL değişimini bekle; olmazsa manuel akışa geç
                    var softDeadline = DateTime.Now.AddSeconds(6);
                    while (DateTime.Now < softDeadline)
                    {
                        if (!driver.Url.Contains("login.aspx")) break;
                        await Task.Delay(300);
                    }

                    if (driver.Url.Contains("login.aspx"))
                    {
                        _logger.LogInformation("Hala login sayfasındayız, manuel login akışına geçiliyor...");

                        // Manuel login - daha esnek element bulma
                        IWebElement usernameField = null;
                        IWebElement passwordField = null;
                        IWebElement loginButton = null;

                        // Username için öncelik: kadi/username → placeholder içeren text input → görünen ilk text input
                        var usernameSelectors = new[]
                        {
                            By.Name("kadi"), By.Id("kadi"), By.CssSelector("input[name='kadi']"), By.Id("username"), By.CssSelector("#username")
                        };
                        foreach (var sel in usernameSelectors)
                        { try { usernameField = wait.Until(d => d.FindElement(sel)); if (usernameField.Displayed) { _logger.LogInformation($"Username field bulundu: {sel}"); break; } } catch { } }
                        if (usernameField == null)
                        {
                            try { usernameField = driver.FindElements(By.CssSelector("input[type='text']")).FirstOrDefault(e => (e.GetAttribute("placeholder") ?? "").Contains("Kullanıcı")); } catch { }
                            if (usernameField != null) _logger.LogInformation("Username field bulundu: input[type=text][placeholder*=Kullanıcı]");
                        }
                        if (usernameField == null)
                        { try { usernameField = driver.FindElements(By.CssSelector("input[type='text']")).FirstOrDefault(e => e.Displayed && e.Enabled); } catch { }
                        }

                        // Password için: doğrudan input[type=password]
                        try { passwordField = driver.FindElements(By.CssSelector("input[type='password']")).FirstOrDefault(e => e.Displayed && e.Enabled); } catch { }
                        if (passwordField == null)
                        {
                            var pwdSelectors = new[] { By.Name("sifre"), By.Id("sifre"), By.CssSelector("input[name='sifre']") };
                            foreach (var sel in pwdSelectors) { try { passwordField = driver.FindElement(sel); if (passwordField.Displayed) { _logger.LogInformation($"Password field bulundu: {sel}"); break; } } catch { } }
                        }

                        // Login butonu: submit
                        var buttonSelectors = new[] { By.Id("btnLogin"), By.Name("GirisEk"), By.CssSelector("input[type='submit']"), By.XPath("//button[@type='submit']") };
                        foreach (var sel in buttonSelectors) { try { loginButton = driver.FindElement(sel); if (loginButton.Displayed) { _logger.LogInformation($"Login button bulundu: {sel}"); break; } } catch { } }

                        if (usernameField != null && passwordField != null && loginButton != null)
                        {
                            try
                            {
                                wait.Until(d => usernameField.Displayed && usernameField.Enabled);
                                wait.Until(d => passwordField.Displayed && passwordField.Enabled);
                                wait.Until(d => loginButton.Displayed && loginButton.Enabled);

                                ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value = '';", usernameField);
                                usernameField.SendKeys("test");
                                ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value = '';", passwordField);
                                passwordField.SendKeys("test3434");
                                ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", loginButton);
                                _logger.LogInformation("Manuel login tetiklendi (JS)");
                            }
                            catch
                            {
                                usernameField.Clear(); usernameField.SendKeys("test");
                                passwordField.Clear(); passwordField.SendKeys("test3434");
                                loginButton.Click();
                                _logger.LogInformation("Manuel login tetiklendi (normal)");
                            }

                            // Navigasyonu bekle
                            var hardDeadline = DateTime.Now.AddSeconds(20);
                            while (DateTime.Now < hardDeadline)
                            {
                                if (!driver.Url.Contains("login.aspx")) break;
                                await Task.Delay(300);
                            }
                        }
                    }
                }
                catch (Exception jsLoginEx)
                {
                    _logger.LogWarning($"Hızlı JS login hata: {jsLoginEx.Message}");
                    
                    // Manuel login - daha esnek element bulma (exception olduğunda)
                    IWebElement usernameField = null;
                    IWebElement passwordField = null;
                    IWebElement loginButton = null;
                    
                    // Farklı selector'ları dene - login sayfasındaki gerçek alanlara göre
                    var usernameSelectors = new[]
                    {
                        By.Name("ctl00$Robin"),
                        By.Id("ctl00_Robin"),
                        By.CssSelector("input[name='ctl00$Robin']"),
                        By.XPath("//input[@name='ctl00$Robin']"),
                        By.XPath("//input[@type='text']"),
                        By.Name("kadi"),
                        By.Id("kadi"),
                        By.CssSelector("input[name='kadi']"),
                        By.XPath("//input[@name='kadi']"),
                        By.XPath("//input[@placeholder='Kullanıcı Adı']")
                    };
                    
                    var passwordSelectors = new[]
                    {
                        By.Name("ctl00$Robin"),
                        By.Id("ctl00_Robin"),
                        By.CssSelector("input[name='ctl00$Robin']"),
                        By.XPath("//input[@name='ctl00$Robin']"),
                        By.XPath("//input[@type='password']"),
                        By.Name("sifre"),
                        By.Id("sifre"),
                        By.CssSelector("input[name='sifre']"),
                        By.XPath("//input[@name='sifre']"),
                        By.XPath("//input[@placeholder='Şifre']")
                    };
                    
                    var buttonSelectors = new[]
                    {
                        By.Name("ctl00$CPH$btnA2VeriGonder"),
                        By.Id("ctl00_CPH_btnA2VeriGonder"),
                        By.CssSelector("input[name='ctl00$CPH$btnA2VeriGonder']"),
                        By.XPath("//input[@name='ctl00$CPH$btnA2VeriGonder']"),
                        By.CssSelector("input[type='submit']"),
                        By.XPath("//input[@type='submit']"),
                        By.Name("GirisEk"),
                        By.CssSelector("input[value='Giris']"),
                        By.XPath("//button[@type='submit']")
                    };
                    
                    // Username field'ı bul
                    foreach (var selector in usernameSelectors)
                    {
                        try
                        {
                            usernameField = wait.Until(d => d.FindElement(selector));
                            _logger.LogInformation($"Username field bulundu: {selector}");
                            break;
                        }
                        catch { }
                    }
                    
                    // Password field'ı bul
                    foreach (var selector in passwordSelectors)
                    {
                        try
                        {
                            passwordField = driver.FindElement(selector);
                            _logger.LogInformation($"Password field bulundu: {selector}");
                            break;
                        }
                        catch { }
                    }
                    
                    // Login button'ı bul
                    foreach (var selector in buttonSelectors)
                    {
                        try
                        {
                            loginButton = driver.FindElement(selector);
                            _logger.LogInformation($"Login button bulundu: {selector}");
                            break;
                        }
                        catch { }
                    }
                    
                    if (usernameField != null && passwordField != null && loginButton != null)
                    {
                        try
                        {
                            // Element'lerin etkileşime hazır olmasını bekle
                            wait.Until(d => usernameField.Displayed && usernameField.Enabled);
                            wait.Until(d => passwordField.Displayed && passwordField.Enabled);
                            wait.Until(d => loginButton.Displayed && loginButton.Enabled);
                            
                            // JavaScript ile temizleme ve doldurma
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value = '';", usernameField);
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value = 'test';", usernameField);
                            
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value = '';", passwordField);
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value = 'test3434';", passwordField);
                            
                            // JavaScript ile tıklama
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", loginButton);
                            _logger.LogInformation("JavaScript ile manuel login başarılı");
                        }
                        catch (Exception jsEx)
                        {
                            _logger.LogWarning($"JavaScript login başarısız, normal yöntem deneniyor: {jsEx.Message}");
                            
                            try
                            {
                                // Element'lerin hala geçerli olduğundan emin ol
                                if (usernameField != null && passwordField != null && loginButton != null)
                                {
                                    // Element'lerin etkileşime hazır olmasını bekle
                                    wait.Until(d => usernameField.Displayed && usernameField.Enabled);
                                    wait.Until(d => passwordField.Displayed && passwordField.Enabled);
                                    wait.Until(d => loginButton.Displayed && loginButton.Enabled);
                                    
                                    // Normal yöntem
                                    usernameField.Clear();
                                    usernameField.SendKeys("test");
                                    
                                    passwordField.Clear();
                                    passwordField.SendKeys("test3434");
                                    
                                    loginButton.Click();
                                    _logger.LogInformation("Normal manuel login başarılı");
                                }
                                else
                                {
                                    _logger.LogError("Element'ler geçersiz, login başarısız!");
                                    return (false, "Login elementleri geçersiz", "");
                                }
                            }
                            catch (Exception normalEx)
                            {
                                _logger.LogError($"Normal login de başarısız: {normalEx.Message}");
                                return (false, $"Login başarısız: {normalEx.Message}", "");
                            }
                        }
                    }
                    else
                    {
                        _logger.LogError("Form alanları bulunamadı!");
                        return (false, "Form alanları bulunamadı", "");
                    }
                }
                // Login tamamlandı mı?
                var loginWaitUntil = DateTime.Now.AddSeconds(12);
                while (DateTime.Now < loginWaitUntil)
                {
                    if (!driver.Url.Contains("login.aspx")) break;
                    await Task.Delay(300);
                }
                
                // Login kontrolü
                var currentUrl = driver.Url;
                _logger.LogInformation($"Login sonrası URL: {currentUrl}");
                
                if (currentUrl.Contains("login.aspx"))
                {
                    _logger.LogError("Login başarısız!");
                    return (false, "Login başarısız", "");
                }
                
                _logger.LogInformation("Login başarılı! Ana sayfa yüklenmesini bekliyor...");
                
                // Ana sayfanın tamamen yüklenmesini bekle
                try
                {
                    wait.Until(d => d.FindElement(By.TagName("body")));
                    await Task.Delay(5000); // Ana sayfa yüklenme süresini bekle
                    
                    // Ana sayfa yüklendikten sonra URL'yi kontrol et
                    var mainPageUrl = driver.Url;
                    _logger.LogInformation($"Ana sayfa URL: {mainPageUrl}");
                    
                    // Eğer hala login sayfasındaysa, tekrar deneme
                    if (mainPageUrl.Contains("login.aspx"))
                    {
                        _logger.LogWarning("Hala login sayfasındayız, tekrar login deneniyor...");
                        await Task.Delay(3000);
                        
                        // Tekrar login butonuna bas
                        try
                        {
                            var loginButton = driver.FindElement(By.Name("ctl00$CPH$btnA2VeriGonder"));
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", loginButton);
                            await Task.Delay(8000);
                        }
                        catch { }
                    }
                    
                    // Ana sayfa yüklendikten sonra sayfa kaynağını kontrol et
                    var mainPageSource = driver.PageSource;
                    _logger.LogInformation($"Ana sayfa kaynağı (ilk 1000 karakter): {mainPageSource.Substring(0, Math.Min(1000, mainPageSource.Length))}");
                    
                    // Ana sayfada menü elementlerini ara
                    var menuElements = driver.FindElements(By.XPath("//a[contains(@href, 'FiloModulu')]"));
                    _logger.LogInformation($"Ana sayfada {menuElements.Count} adet Filo modülü linki bulundu");
                    
                    if (menuElements.Count > 0)
                    {
                        _logger.LogInformation("Ana sayfa başarıyla yüklendi, menü elementleri mevcut");
                    }
                    else
                    {
                        _logger.LogWarning("Ana sayfa yüklendi ama menü elementleri bulunamadı");
                    }
                }
                catch (Exception mainPageEx)
                {
                    _logger.LogWarning($"Ana sayfa yükleme hatası: {mainPageEx.Message}");
                }
                
                _logger.LogInformation("Hedef rapor sayfasına gidiliyor...");
                
                // Hedef sayfaya git
                driver.Navigate().GoToUrl(targetUrl);
                wait.Until(d => { try { var s = ((IJavaScriptExecutor)d).ExecuteScript("return document.readyState"); return s?.ToString()=="interactive"||s?.ToString()=="complete"; } catch { return false; } });
                await Task.Delay(1200);
                
                // Filo Satış sayfasının yüklenmesini bekle
                try
                {
                    wait.Until(d => d.FindElement(By.TagName("body")));
                    await Task.Delay(3000);
                    
                    var filoSatisUrl = driver.Url;
                    _logger.LogInformation($"Filo Satış sayfası URL: {filoSatisUrl}");
                    
                    if (filoSatisUrl.Contains("login.aspx"))
                    {
                        _logger.LogError("Filo Satış sayfasına erişim reddedildi, login gerekli!");
                        return (false, "Filo Satış sayfasına erişim reddedildi", "");
                    }
                }
                catch (Exception filoSatisEx)
                {
                    _logger.LogWarning($"Filo Satış sayfası yükleme hatası: {filoSatisEx.Message}");
                }
                
                _logger.LogInformation("Rapor sayfası yüklendi. Tarih filtreleri ayarlanıyor...");
                
                // Sayfa kaynağını kontrol et
                var currentPageSource = driver.PageSource;
                _logger.LogInformation($"Filo Satış sayfası kaynağı (ilk 1000 karakter): {currentPageSource.Substring(0, Math.Min(1000, currentPageSource.Length))}");
                
                // Tarih filtrelerini ayarla - daha esnek yaklaşım
                IWebElement startDateField = null;
                IWebElement endDateField = null;
                
                // Sayfa kaynağını tekrar kontrol et
                var pageSourceAfterNav = driver.PageSource;
                _logger.LogInformation($"Navigasyon sonrası sayfa kaynağı (ilk 2000 karakter): {pageSourceAfterNav.Substring(0, Math.Min(2000, pageSourceAfterNav.Length))}");
                
                // Tüm input alanlarını bul ve logla
                var allInputsOnPage = driver.FindElements(By.TagName("input"));
                _logger.LogInformation($"Sayfada {allInputsOnPage.Count} adet input alanı bulundu");
                
                foreach (var input in allInputsOnPage)
                {
                    try
                    {
                        var name = input.GetAttribute("name");
                        var id = input.GetAttribute("id");
                        var type = input.GetAttribute("type");
                        var value = input.GetAttribute("value");
                        _logger.LogInformation($"Input: name='{name}', id='{id}', type='{type}', value='{value}'");
                    }
                    catch { }
                }
                
                // Farklı yöntemlerle tarih alanlarını bul - resimdeki alanlara göre
                var dateFieldSelectors = new[]
                {
                    // Resimden görülen gerçek alanlar - Başlangıç tarihi (1.06.2025 formatında)
                    ("name", "ctl00$CPH$dtpTarih$dtpTarih$Date1"),
                    ("id", "ctl00_CPH_dtpTarih_dtpTarih_Date1"),
                    ("css", "input[name='ctl00$CPH$dtpTarih$dtpTarih$Date1']"),
                    ("xpath", "//input[@name='ctl00$CPH$dtpTarih$dtpTarih$Date1']"),
                    // Mükerrer sayfası: dtpSatis
                    ("name", "ctl00$CPH$dtpSatis$dtpSatis$Date1"),
                    ("id", "ctl00_CPH_dtpSatis_dtpSatis_Date1"),
                    ("css", "input[name='ctl00$CPH$dtpSatis$dtpSatis$Date1']"),
                    ("xpath", "//input[@name='ctl00$CPH$dtpSatis$dtpSatis$Date1']"),
                    
                    // Resimden görülen gerçek alanlar - Bitiş tarihi (30.06.2025 formatında)
                    ("name", "ctl00$CPH$dtpTarih$dtpTarih$Date2"),
                    ("id", "ctl00_CPH_dtpTarih_dtpTarih_Date2"),
                    ("css", "input[name='ctl00$CPH$dtpTarih$dtpTarih$Date2']"),
                    ("xpath", "//input[@name='ctl00$CPH$dtpTarih$dtpTarih$Date2']"),
                    // Mükerrer sayfası: dtpSatis
                    ("name", "ctl00$CPH$dtpSatis$dtpSatis$Date2"),
                    ("id", "ctl00_CPH_dtpSatis_dtpSatis_Date2"),
                    ("css", "input[name='ctl00$CPH$dtpSatis$dtpSatis$Date2']"),
                    ("xpath", "//input[@name='ctl00$CPH$dtpSatis$dtpSatis$Date2']"),
                    
                    // Eski selector'lar - yedek olarak
                    ("name", "ctl00$ContentPlaceHolder1$txtBaslangicTarih"),
                    ("name", "ctl00$ContentPlaceHolder1$txtBaslangic"),
                    ("name", "txtBaslangicTarih"),
                    ("name", "txtBaslangic"),
                    ("name", "BaslangicTarih"),
                    ("name", "Baslangic"),
                    
                    // Eski selector'lar - yedek olarak
                    ("name", "ctl00$ContentPlaceHolder1$txtBitisTarih"),
                    ("name", "ctl00$ContentPlaceHolder1$txtBitis"),
                    ("name", "txtBitisTarih"),
                    ("name", "txtBitis"),
                    ("name", "BitisTarih"),
                    ("name", "Bitis"),
                    
                    // ID'ler - yedek olarak
                    ("id", "ctl00_ContentPlaceHolder1_txtBaslangicTarih"),
                    ("id", "ctl00_ContentPlaceHolder1_txtBaslangic"),
                    ("id", "ctl00_ContentPlaceHolder1_txtBitisTarih"),
                    ("id", "ctl00_ContentPlaceHolder1_txtBitis"),
                    ("id", "txtBaslangicTarih"),
                    ("id", "txtBaslangic"),
                    ("id", "txtBitisTarih"),
                    ("id", "txtBitis"),
                    
                    // CSS Selector'lar - daha geniş arama
                    ("css", "input[name*='Date1']"),
                    ("css", "input[name*='Date2']"),
                    ("css", "input[name*='Baslangic']"),
                    ("css", "input[name*='Bitis']"),
                    ("css", "input[name*='txtBaslangic']"),
                    ("css", "input[name*='txtBitis']"),
                    ("css", "input[type='text'][name*='Tarih']"),
                    ("css", "input[type='text'][name*='Baslangic']"),
                    ("css", "input[type='text'][name*='Bitis']"),
                    
                    // Resimden görülen spesifik alanlar - Başlangıç tarihi
                    ("xpath", "//input[@placeholder='Başlangıç']"),
                    ("xpath", "//input[contains(@placeholder, 'Başlangıç')]"),
                    ("xpath", "//input[contains(@placeholder, 'Start')]"),
                    ("xpath", "//input[contains(@placeholder, 'Başlangıç Tarihi')]"),
                    
                    // Resimden görülen spesifik alanlar - Bitiş tarihi
                    ("xpath", "//input[@placeholder='Bitiş']"),
                    ("xpath", "//input[contains(@placeholder, 'Bitiş')]"),
                    ("xpath", "//input[contains(@placeholder, 'End')]"),
                    ("xpath", "//input[contains(@placeholder, 'Bitiş Tarihi')]"),
                    
                    // XPath'ler - daha geniş arama
                    ("xpath", "//input[contains(@name, 'Date1')]"),
                    ("xpath", "//input[contains(@name, 'Date2')]"),
                    ("xpath", "//input[contains(@name, 'Baslangic')]"),
                    ("xpath", "//input[contains(@name, 'Bitis')]"),
                    ("xpath", "//input[contains(@name, 'txtBaslangic')]"),
                    ("xpath", "//input[contains(@name, 'txtBitis')]"),
                    ("xpath", "//input[@type='text' and contains(@name, 'Tarih')]"),
                    ("xpath", "//input[@type='text' and contains(@name, 'Baslangic')]"),
                    ("xpath", "//input[@type='text' and contains(@name, 'Bitis')]")
                };
                
                _logger.LogInformation("Tarih alanları aranıyor...");
                // Önce doğrudan bilinen ID'lerle dene (Mükerrer)
                if ((startDateField == null || endDateField == null) && targetUrl.Contains("AracGunlukMukerrerSatis.aspx", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        startDateField = driver.FindElements(By.Id("ctl00_CPH_dtpSatis_dtpSatis_Date1")).FirstOrDefault();
                        endDateField = driver.FindElements(By.Id("ctl00_CPH_dtpSatis_dtpSatis_Date2")).FirstOrDefault();
                        if (startDateField != null && endDateField != null)
                        {
                            _logger.LogInformation("Mükerrer: start/end alanları ID üzerinden bulundu");
                        }
                    }
                    catch { }
                }
                
                // Başlangıç tarihi alanını bul - eğer hâlâ bulunamadıysa selector listesiyle ara
                if (startDateField == null)
                {
                    var startDateSelectors = dateFieldSelectors.Where(s => s.Item2.Contains("Date1") || s.Item2.Contains("Baslangic") || s.Item2.Contains("Başlangıç") || s.Item2.Contains("Start")).ToArray();
                    foreach (var (method, selector) in startDateSelectors)
                    {
                        try
                        {
                            if (method == "name")
                            {
                                startDateField = wait.Until(d => d.FindElement(By.Name(selector)));
                                _logger.LogInformation($"Başlangıç tarihi alanı name='{selector}' ile bulundu");
                                break;
                            }
                            else if (method == "id")
                            {
                                startDateField = wait.Until(d => d.FindElement(By.Id(selector)));
                                _logger.LogInformation($"Başlangıç tarihi alanı id='{selector}' ile bulundu");
                                break;
                            }
                            else if (method == "css")
                            {
                                startDateField = wait.Until(d => d.FindElement(By.CssSelector(selector)));
                                _logger.LogInformation($"Başlangıç tarihi alanı CSS='{selector}' ile bulundu");
                                break;
                            }
                            else if (method == "xpath")
                            {
                                startDateField = wait.Until(d => d.FindElement(By.XPath(selector)));
                                _logger.LogInformation($"Başlangıç tarihi alanı XPath='{selector}' ile bulundu");
                                break;
                            }
                        }
                        catch { }
                    }
                }
                
                // Bitiş tarihi alanını bul - eğer hâlâ bulunamadıysa selector listesiyle ara
                if (endDateField == null)
                {
                    var endDateSelectors = dateFieldSelectors.Where(s => s.Item2.Contains("Date2") || s.Item2.Contains("Bitis") || s.Item2.Contains("Bitiş") || s.Item2.Contains("End")).ToArray();
                    foreach (var (method, selector) in endDateSelectors)
                    {
                        try
                        {
                            if (method == "name")
                            {
                                endDateField = wait.Until(d => d.FindElement(By.Name(selector)));
                                _logger.LogInformation($"Bitiş tarihi alanı name='{selector}' ile bulundu");
                                break;
                            }
                            else if (method == "id")
                            {
                                endDateField = wait.Until(d => d.FindElement(By.Id(selector)));
                                _logger.LogInformation($"Bitiş tarihi alanı id='{selector}' ile bulundu");
                                break;
                            }
                            else if (method == "css")
                            {
                                endDateField = wait.Until(d => d.FindElement(By.CssSelector(selector)));
                                _logger.LogInformation($"Bitiş tarihi alanı CSS='{selector}' ile bulundu");
                                break;
                            }
                            else if (method == "xpath")
                            {
                                endDateField = wait.Until(d => d.FindElement(By.XPath(selector)));
                                _logger.LogInformation($"Bitiş tarihi alanı XPath='{selector}' ile bulundu");
                                break;
                            }
                        }
                        catch { }
                    }
                }
                
                if (startDateField != null && endDateField != null)
                {
                    _logger.LogInformation("Tarih alanları bulundu. Değerler giriliyor...");
                    
                    // Tarih formatı: Mükerrer sayfada d/MM/yyyy daha tutarlı
                    var isMukerrer = targetUrl.Contains("AracGunlukMukerrerSatis.aspx", StringComparison.OrdinalIgnoreCase);
                    var startDateStr = isMukerrer ? startDate.ToString("d/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) : startDate.ToString("d.MM.yyyy");
                    var endDateStr   = isMukerrer ? endDate.ToString("d/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)   : endDate.ToString("d.MM.yyyy");
                    var startDateAlt = isMukerrer ? startDate.ToString("dd.MM.yyyy") : startDate.ToString("d/M/yyyy");
                    var endDateAlt   = isMukerrer ? endDate.ToString("dd.MM.yyyy")   : endDate.ToString("d/M/yyyy");
                    
                    _logger.LogInformation($"Girilecek tarih değerleri: {startDateStr} - {endDateStr}");
                    
                    // Önce JS ile readonly engelini kaldırıp değerleri doğrudan yaz
                    try
                    {
                        var jsFill = $@"
                            var s=arguments[0], e=arguments[1];
                            try {{ s.removeAttribute('readonly'); }} catch(_){{}}
                            try {{ e.removeAttribute('readonly'); }} catch(_){{}}
                            s.value='{startDateStr}';
                            e.value='{endDateStr}';
                            s.dispatchEvent(new Event('input', {{bubbles:true}}));
                            e.dispatchEvent(new Event('input', {{bubbles:true}}));
                            s.dispatchEvent(new Event('change', {{bubbles:true}}));
                            e.dispatchEvent(new Event('change', {{bubbles:true}}));
                        ";
                        ((IJavaScriptExecutor)driver).ExecuteScript(jsFill, startDateField, endDateField);
                        await Task.Delay(500);

                        var actualStartValue = startDateField.GetAttribute("value");
                        var actualEndValue = endDateField.GetAttribute("value");
                        _logger.LogInformation($"JS yazım sonrası: {actualStartValue} - {actualEndValue}");
                        
                        if (string.IsNullOrWhiteSpace(actualStartValue) || string.IsNullOrWhiteSpace(actualEndValue) || actualStartValue == actualEndValue)
                        {
                            // Manuel giriş fallback
                            try { startDateField.Clear(); } catch { ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value=''", startDateField); }
                            await Task.Delay(200);
                            startDateField.SendKeys(startDateStr);
                            await Task.Delay(200);
                            startDateField.SendKeys(Keys.Tab);
                            await Task.Delay(200);
                            
                            try { endDateField.Clear(); } catch { ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].value=''", endDateField); }
                            await Task.Delay(200);
                            endDateField.SendKeys(endDateStr);
                            await Task.Delay(200);
                            endDateField.SendKeys(Keys.Tab);
                            await Task.Delay(400);

                            actualStartValue = startDateField.GetAttribute("value");
                            actualEndValue = endDateField.GetAttribute("value");
                            _logger.LogInformation($"Manuel yazım sonrası: {actualStartValue} - {actualEndValue}");

                            if (string.IsNullOrWhiteSpace(actualStartValue) || string.IsNullOrWhiteSpace(actualEndValue))
                            {
                                // Alternatif format dene
                                ((IJavaScriptExecutor)driver).ExecuteScript(jsFill.Replace("{startDateStr}", startDateAlt).Replace("{endDateStr}", endDateAlt), startDateField, endDateField);
                                await Task.Delay(400);
                                actualStartValue = startDateField.GetAttribute("value");
                                actualEndValue = endDateField.GetAttribute("value");
                                _logger.LogInformation($"Alternatif format sonrası: {actualStartValue} - {actualEndValue}");
                            }
                        }

                        // Event tetikleme
                        var dateScript = $@"
                            arguments[0].dispatchEvent(new Event('change', {{ bubbles: true }}));
                            arguments[1].dispatchEvent(new Event('change', {{ bubbles: true }}));
                            arguments[0].dispatchEvent(new Event('blur', {{ bubbles: true }}));
                            arguments[1].dispatchEvent(new Event('blur', {{ bubbles: true }}));
                        ";
                        ((IJavaScriptExecutor)driver).ExecuteScript(dateScript, startDateField, endDateField);
                        await Task.Delay(600);
                    }
                    catch (Exception dateEx)
                    {
                        _logger.LogWarning($"Manuel tarih girişi başarısız: {dateEx.Message}. JavaScript ile denenecek...");
                        
                        // JavaScript ile tarih değerlerini gir
                        try
                        {
                            var dateScript = $@"
                                arguments[0].value = '{startDateStr}';
                                arguments[1].value = '{endDateStr}';
                                // Tarih değişikliklerini tetikle
                                arguments[0].dispatchEvent(new Event('change', {{ bubbles: true }}));
                                arguments[1].dispatchEvent(new Event('change', {{ bubbles: true }}));
                                arguments[0].dispatchEvent(new Event('blur', {{ bubbles: true }}));
                                arguments[1].dispatchEvent(new Event('blur', {{ bubbles: true }}));
                                arguments[0].dispatchEvent(new Event('input', {{ bubbles: true }}));
                                arguments[1].dispatchEvent(new Event('input', {{ bubbles: true }}));
                                try {{ arguments[0].closest('form').dispatchEvent(new Event('submit', {{ bubbles: true }})); }} catch(e){{}}
                            ";
                            
                            ((IJavaScriptExecutor)driver).ExecuteScript(dateScript, startDateField, endDateField);
                            _logger.LogInformation($"JavaScript ile tarih değerleri girildi ve event'ler tetiklendi: {startDateStr} - {endDateStr}");
                            
                            await Task.Delay(800); // Event'lerin işlenmesini bekle
                        }
                        catch (Exception jsDateEx)
                        {
                            _logger.LogError($"JavaScript ile tarih girişi de başarısız: {jsDateEx.Message}");
                        }
                    }
                }
                else
                {
                    _logger.LogWarning("Tarih alanları bulunamadı, JavaScript ile denenecek...");
                    
                    // JavaScript ile tarih alanlarını bul ve değerleri gir
                    try
                    {
                        var startDateStr = startDate.ToString("d.MM.yyyy");
                        var endDateStr = endDate.ToString("d.MM.yyyy");
                        
                        var jsDateScript = $@"
                            // Başlangıç tarihi alanını bul ve değer gir
                            var startField = document.querySelector('input[name*=""dtpTarih$dtpTarih$Date1""]') ||
                                           document.querySelector('input[name*=""dtpSatis$dtpSatis$Date1""]') || 
                                           document.querySelector('input[name*=""Date1""]') || 
                                           document.querySelector('input[name*=""Baslangic""]') ||
                                           document.querySelector('input[placeholder*=""Başlangıç""]');
                            if (startField) {{
                                startField.value = '{startDateStr}';
                                startField.dispatchEvent(new Event('change', {{ bubbles: true }}));
                                startField.dispatchEvent(new Event('blur', {{ bubbles: true }}));
                                startField.dispatchEvent(new Event('input', {{ bubbles: true }}));
                                console.log('Başlangıç tarihi girildi:', '{startDateStr}');
                            }}
                            
                            // Bitiş tarihi alanını bul ve değer gir
                            var endField = document.querySelector('input[name*=""dtpTarih$dtpTarih$Date2""]') ||
                                          document.querySelector('input[name*=""dtpSatis$dtpSatis$Date2""]') || 
                                          document.querySelector('input[name*=""Date2""]') || 
                                          document.querySelector('input[name*=""Bitis""]') ||
                                          document.querySelector('input[placeholder*=""Bitiş""]');
                            if (endField) {{
                                endField.value = '{endDateStr}';
                                endField.dispatchEvent(new Event('change', {{ bubbles: true }}));
                                endField.dispatchEvent(new Event('blur', {{ bubbles: true }}));
                                endField.dispatchEvent(new Event('input', {{ bubbles: true }}));
                                console.log('Bitiş tarihi girildi:', '{endDateStr}');
                            }}
                            
                            return {{
                                startFound: startField !== null,
                                endFound: endField !== null,
                                startValue: startField ? startField.value : 'not found',
                                endValue: endField ? endField.value : 'not found'
                            }};
                        ";
                        
                        var result = ((IJavaScriptExecutor)driver).ExecuteScript(jsDateScript);
                        _logger.LogInformation($"JavaScript tarih girişi sonucu: {result}");
                        
                        if (result != null)
                        {
                            _logger.LogInformation("JavaScript ile tarih değerleri girildi");
                        }
                        
                        await Task.Delay(3000); // Event'lerin işlenmesini bekle
                    }
                    catch (Exception jsEx)
                    {
                        _logger.LogError($"JavaScript ile tarih girişi başarısız: {jsEx.Message}");
                    }
                }
                    
                        await Task.Delay(800); // Tarih değişikliklerinin işlenmesini bekle

                // Mükerrer sayfasında: 3. export ikonu → Raporla (önce)
                try
                {
                    var thirdIcon = driver.FindElements(By.CssSelector("input[name='icon-input']"))
                                          .Where(x => x.Displayed && x.Enabled).ElementAtOrDefault(2);
                    if (thirdIcon != null)
                    {
                        ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", thirdIcon);
                        _logger.LogInformation("Mükerrer: 3. export ikonu seçildi");
                        await Task.Delay(500);
                    }
                }
                catch (Exception ex) { _logger.LogWarning($"Mükerrer: export ikon seçimi hatası: {ex.Message}"); }

                // Dönem seçimlerini tamamen temizle (seçili tekil dönemleri kaldır)
                try
                {
                    var periodCheckboxes = driver.FindElements(By.CssSelector("input[type='checkbox'][name*='ctl00$CPH$chcDonem$chcDonem$chk']"));
                    int cleared = 0;
                    foreach (var cb in periodCheckboxes)
                    {
                        try
                        {
                            if (cb.Selected)
                            {
                                ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", cb);
                                cleared++;
                            }
                        }
                        catch { }
                    }
                    if (cleared > 0)
                    {
                        _logger.LogInformation($"Dönem alt seçimleri temizlendi: {cleared} adet işaret kaldırıldı");
                        await Task.Delay(300);
                    }

                    // Tümü'nu bir kez işaretleyip tekrar kaldırarak server-side state'i tazele
                    var donemAll = driver.FindElements(By.Name("ctl00$CPH$chcDonem$chcDonem$chktumu$chc")).FirstOrDefault();
                    if (donemAll != null)
                    {
                        ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", donemAll);
                        await Task.Delay(200);
                        ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", donemAll);
                        _logger.LogInformation("Dönem -> Tümü toggle yapıldı (aç/kapat)");
                        await Task.Delay(300);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Dönem seçimleri temizlenirken hata: {ex.Message}");
                }

                // Saat alanlarını garantiye al (00:00 - 23:59)
                try
                {
                    var startTimeField = driver.FindElements(By.Name("ctl00$CPH$dtpTarih$dtpTarih$Date1Time1")).FirstOrDefault()
                                         ?? driver.FindElements(By.Name("ctl00$CPH$dtpSatis$dtpSatis$Date1Time1")).FirstOrDefault();
                    var endTimeField = driver.FindElements(By.Name("ctl00$CPH$dtpTarih$dtpTarih$Date2Time1")).FirstOrDefault()
                                       ?? driver.FindElements(By.Name("ctl00$CPH$dtpSatis$dtpSatis$Date2Time1")).FirstOrDefault();
                    if (startTimeField != null)
                    {
                        startTimeField.Clear();
                        startTimeField.SendKeys("00:00");
                    }
                    if (endTimeField != null)
                    {
                        endTimeField.Clear();
                        endTimeField.SendKeys("23:59");
                    }
                    _logger.LogInformation("Saat alanları 00:00 - 23:59 olarak ayarlandı");
                    await Task.Delay(300);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Saat alanları ayarlanırken hata: {ex.Message}");
                }
                
                // Mükerrer sayfasında önce export (Excel) seçilecek, sonra Raporla tıklanacak.
                // Bu yüzden burada Raporla'ya basmayı atlıyoruz; aşağıdaki Excel+Raporla akışı kullanılacak.

                // Tercih edilen hızlı akış: önce Excel (3. seçenek) seç, sonra tek sefer 'Raporla'
                try
                {
                    _logger.LogInformation("Hızlı akış: 3. Excel seçeneğini seç -> tek sefer Raporla");

                    // 1) 3. Excel ikonunu/ radyosunu seç
                    var selectThirdRadioScript = @"
                        function isVisible(el){
                            if(!el) return false; var r = el.getBoundingClientRect();
                            return r.width>0 && r.height>0;
                        }
                        var radios = Array.from(document.querySelectorAll(""input[type='radio'][name='icon-input']""))
                            .filter(isVisible);
                        if(radios.length>=3){
                            radios[2].click();
                            return 'radio-3-clicked';
                        }
                        // yedek: ikon img'leri soldan sağa sırala ve 3.'yü tıkla
                        var imgs = Array.from(document.querySelectorAll('img'))
                            .filter(function(img){
                                var w = (parseInt(img.getAttribute('width')||'0',10)||img.width||0);
                                var h = (parseInt(img.getAttribute('height')||'0',10)||img.height||0);
                                return w<=28 && h<=28; // küçük ikonlar
                            })
                            .sort(function(a,b){ return a.getBoundingClientRect().left - b.getBoundingClientRect().left;});
                        if (imgs.length >= 3){ imgs[2].click(); return 'img-3-clicked'; }
                        return 'not-found';";

                    var iconClickResult = (string?)((IJavaScriptExecutor)driver).ExecuteScript(selectThirdRadioScript) ?? string.Empty;
                    _logger.LogInformation($"Excel seçim sonucu: {iconClickResult}");
                    await Task.Delay(800);

                    // 2) 'Raporla' butonunu bul ve tek sefer tıkla (Excel seçimi yapıldıktan sonra)
                    IWebElement? reportButtonSingle = null;
                    var reportSelectors = new[]
                    {
                        By.Name("ctl00$CPH$AsisButton1$AsisButton1_innerButton"),
                        By.Id("ctl00_CPH_AsisButton1_AsisButton1_innerButton"),
                        By.CssSelector("input[name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']"),
                        By.XPath("//input[@name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']"),
                        By.XPath("//input[@value='Raporla']"),
                        By.XPath("//button[contains(text(), 'Raporla')]")
                    };
                    foreach (var sel in reportSelectors)
                    {
                        try { reportButtonSingle = driver.FindElement(sel); break; } catch { }
                    }
                    if (reportButtonSingle != null)
                    {
                        try
                        {
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", reportButtonSingle);
                            _logger.LogInformation("Tek sefer Raporla tıklandı (Excel export)");
                        }
                        catch
                        {
                            reportButtonSingle.Click();
                        }
                        await Task.Delay(8000);
                    }
                    else
                    {
                        _logger.LogWarning("Raporla butonu bulunamadı, fallback akışlarına geçilecek");
                    }
                }
                catch (Exception fastEx)
                {
                    _logger.LogWarning($"Hızlı Excel akışı hatası: {fastEx.Message}");
                }
                
                // Şimdi Excel butonunu bul ve tıkla - basitleştirilmiş yaklaşım
                _logger.LogInformation("Excel butonu aranıyor...");
                
                IWebElement excelButton = null;
                
                // Önce tüm img elementlerini bul ve Excel ile ilgili olanları logla
                var allImages = driver.FindElements(By.TagName("img"));
                _logger.LogInformation($"Sayfada {allImages.Count} adet img elementi bulundu");
                
                // Tüm img elementlerini detaylı olarak logla
                for (int i = 0; i < allImages.Count; i++)
                {
                    try
                    {
                        var img = allImages[i];
                        var src = img.GetAttribute("src");
                        var title = img.GetAttribute("title");
                        var alt = img.GetAttribute("alt");
                        var onclick = img.GetAttribute("onclick");
                        var style = img.GetAttribute("style");
                        var width = img.GetAttribute("width");
                        var height = img.GetAttribute("height");
                        
                        _logger.LogInformation($"Img[{i}]: src='{src}', title='{title}', alt='{alt}', onclick='{onclick}', style='{style}', width='{width}', height='{height}'");
                        
                        // Excel ile ilgili olanları özel olarak işaretle
                        if ((src != null && (src.Contains("excel") || src.Contains("xls"))) ||
                            (title != null && (title.Contains("Excel") || title.Contains("excel"))) ||
                            (alt != null && (alt.Contains("Excel") || alt.Contains("excel"))) ||
                            (onclick != null && (onclick.Contains("Excel") || onclick.Contains("xls") || onclick.Contains("export"))))
                        {
                            _logger.LogInformation($"*** EXCEL İLGİLİ IMG[{i}] BULUNDU: src='{src}', title='{title}', alt='{alt}', onclick='{onclick}' ***");
                            
                            // E harfi ikonu değilse Excel butonu olarak kabul et
                            if (!(src != null && src.Contains("e") && (src.Contains(".png") || src.Contains(".gif"))))
                            {
                                excelButton = img;
                                _logger.LogInformation($"*** EXCEL BUTONU OLARAK KABUL EDİLDİ: Img[{i}] ***");
                                break;
                            }
                            else
                            {
                                _logger.LogInformation($"Bu e harfi ikonu, atlanıyor...");
                            }
                        }
                        
                        // Export butonlarını da kontrol et (10.gif, 11.gif, 12.gif, 13.gif)
                        if (src != null && (src.Contains("10.gif") || src.Contains("11.gif") || src.Contains("12.gif") || src.Contains("13.gif")))
                        {
                            _logger.LogInformation($"*** EXPORT BUTONU BULUNDU: Img[{i}] - {src} ***");
                            excelButton = img;
                            _logger.LogInformation($"*** EXPORT BUTONU OLARAK KABUL EDİLDİ: Img[{i}] ***");
                            break;
                        }
                        
                        // Export butonlarını da kontrol et (10.gif, 11.gif, 12.gif, 13.gif)
                        if (src != null && (src.Contains("10.gif") || src.Contains("11.gif") || src.Contains("12.gif") || src.Contains("13.gif")))
                        {
                            _logger.LogInformation($"*** EXPORT BUTONU BULUNDU: Img[{i}] - {src} ***");
                            excelButton = img;
                            _logger.LogInformation($"*** EXPORT BUTONU OLARAK KABUL EDİLDİ: Img[{i}] ***");
                            break;
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"Img[{i}] özelliklerini okurken hata: {ex.Message}");
                    }
                }
                
                // Eğer img elementlerinde bulunamazsa, a elementlerini kontrol et
                if (excelButton == null)
                {
                    var allLinks = driver.FindElements(By.TagName("a"));
                    _logger.LogInformation($"Sayfada {allLinks.Count} adet a elementi bulundu");
                    
                    // İlk 20 a elementini detaylı logla (çok fazla olduğu için)
                    for (int i = 0; i < Math.Min(20, allLinks.Count); i++)
                    {
                        try
                        {
                            var link = allLinks[i];
                            var href = link.GetAttribute("href");
                            var onclick = link.GetAttribute("onclick");
                            var title = link.GetAttribute("title");
                            var text = link.Text;
                            var style = link.GetAttribute("style");
                            
                            _logger.LogInformation($"Link[{i}]: href='{href}', onclick='{onclick}', title='{title}', text='{text}', style='{style}'");
                            
                            // Excel ile ilgili olanları özel olarak işaretle
                            if ((href != null && (href.Contains("Excel") || href.Contains("xls") || href.Contains("export"))) ||
                                (onclick != null && (onclick.Contains("Excel") || onclick.Contains("xls") || onclick.Contains("export"))) ||
                                (title != null && (title.Contains("Excel") || title.Contains("excel"))) ||
                                (text != null && text.Contains("Excel")))
                            {
                                _logger.LogInformation($"*** EXCEL İLGİLİ LINK[{i}] BULUNDU: href='{href}', onclick='{onclick}', title='{title}', text='{text}' ***");
                                excelButton = link;
                                _logger.LogInformation($"*** EXCEL BUTONU OLARAK KABUL EDİLDİ: Link[{i}] ***");
                                break;
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning($"Link[{i}] özelliklerini okurken hata: {ex.Message}");
                        }
                    }
                }
                
                // Eğer hala bulunamazsa, JavaScript ile bulmayı dene
                if (excelButton == null)
                {
                    _logger.LogInformation("JavaScript ile Excel butonu aranıyor...");
                    
                    try
                    {
                        var jsExcelScript = @"
                            // Tüm img elementlerini kontrol et
                            var images = document.querySelectorAll('img');
                            var excelImages = [];
                            
                            for (var i = 0; i < images.length; i++) {
                                var img = images[i];
                                var src = img.src || '';
                                var title = img.title || '';
                                var alt = img.alt || '';
                                var onclick = img.onclick ? img.onclick.toString() : '';
                                
                                if (src.includes('excel') || src.includes('xls') || 
                                    title.includes('Excel') || title.includes('excel') ||
                                    alt.includes('Excel') || alt.includes('excel') ||
                                    onclick.includes('Excel') || onclick.includes('xls') || onclick.includes('export') ||
                                    src.includes('10.gif') || src.includes('11.gif') || src.includes('12.gif') || src.includes('13.gif')) {
                                    
                                    excelImages.push({
                                        index: i,
                                        src: src,
                                        title: title,
                                        alt: alt,
                                        onclick: onclick
                                    });
                                }
                            }
                            
                            // Tüm a elementlerini kontrol et
                            var links = document.querySelectorAll('a');
                            var excelLinks = [];
                            
                            for (var i = 0; i < links.length; i++) {
                                var link = links[i];
                                var href = link.href || '';
                                var onclick = link.onclick ? link.onclick.toString() : '';
                                var title = link.title || '';
                                var text = link.textContent || '';
                                
                                if (href.includes('Excel') || href.includes('xls') || href.includes('export') ||
                                    onclick.includes('Excel') || onclick.includes('xls') || onclick.includes('export') ||
                                    title.includes('Excel') || title.includes('excel') ||
                                    text.includes('Excel')) {
                                    
                                    excelLinks.push({
                                        index: i,
                                        href: href,
                                        onclick: onclick,
                                        title: title,
                                        text: text
                                    });
                                }
                            }
                            
                            return {
                                excelImages: excelImages,
                                excelLinks: excelLinks,
                                totalImages: images.length,
                                totalLinks: links.length
                            };
                        ";
                        
                        var jsResult = ((IJavaScriptExecutor)driver).ExecuteScript(jsExcelScript);
                        _logger.LogInformation($"JavaScript Excel arama sonucu: {jsResult}");
                        
                        // JavaScript sonucuna göre Excel butonunu bul
                        if (jsResult != null)
                        {
                            var result = jsResult.ToString();
                            _logger.LogInformation($"JavaScript sonucu: {result}");
                            
                            // Eğer JavaScript ile Excel elementi bulunduysa, onu tıkla
                            if (result.Contains("excelImages") && result.Contains("excelLinks"))
                            {
                                var clickScript = @"
                                    // İlk bulunan Excel img elementini tıkla
                                    var excelImgs = document.querySelectorAll('img[src*=""excel""], img[src*=""xls""], img[title*=""Excel""], img[alt*=""Excel""], img[src*=""10.gif""], img[src*=""11.gif""], img[src*=""12.gif""], img[src*=""13.gif""]');
                                    if (excelImgs.length > 0) {
                                        excelImgs[0].click();
                                        return 'img clicked';
                                    }
                                    
                                    // İlk bulunan Excel link elementini tıkla
                                    var excelLinks = document.querySelectorAll('a[href*=""Excel""], a[href*=""xls""], a[onclick*=""Excel""], a[onclick*=""xls""]');
                                    if (excelLinks.length > 0) {
                                        excelLinks[0].click();
                                        return 'link clicked';
                                    }
                                    
                                    return 'no excel element found';
                                ";
                                
                                var clickResult = ((IJavaScriptExecutor)driver).ExecuteScript(clickScript);
                                _logger.LogInformation($"JavaScript Excel tıklama sonucu: {clickResult}");
                                
                                if (clickResult != null && !clickResult.ToString().Contains("no excel element found"))
                                {
                                    _logger.LogInformation("JavaScript ile Excel butonu tıklandı");
                                    await Task.Delay(3000);
                                    
                                    // Şimdi Raporla butonuna bas
                                    IWebElement reportButton = null;
                                    var reportButtonSelectors = new[]
                                    {
                                        By.Name("ctl00$CPH$AsisButton1$AsisButton1_innerButton"),
                                        By.Id("ctl00_CPH_AsisButton1_AsisButton1_innerButton"),
                                        By.CssSelector("input[name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']"),
                                        By.XPath("//input[@name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']"),
                                        By.XPath("//input[@value='Raporla']"),
                                        By.XPath("//button[contains(text(), 'Raporla')]"),
                                        By.CssSelector("input[value='Raporla']"),
                                        By.Name("ctl00$ContentPlaceHolder1$btnRaporla"),
                                        By.Id("ctl00_ContentPlaceHolder1_btnRaporla"),
                                        By.XPath("//input[@type='submit' and contains(@value, 'Rapor')]")
                                    };
                                    
                                    foreach (var selector in reportButtonSelectors)
                                    {
                                        try
                                        {
                                            reportButton = driver.FindElement(selector);
                                            _logger.LogInformation($"Raporla butonu bulundu: {selector}");
                                            break;
                                        }
                                        catch { }
                                    }
                                    
                                    if (reportButton != null)
                                    {
                                        try
                                        {
                                            // JavaScript ile tıklama dene
                                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", reportButton);
                                            _logger.LogInformation("JavaScript ile Raporla butonu tıklandı");
                                        }
                                        catch (Exception jsEx)
                                        {
                                            _logger.LogWarning($"JavaScript tıklama başarısız: {jsEx.Message}. Normal tıklama deneniyor...");
                                            reportButton.Click();
                                            _logger.LogInformation("Normal Raporla butonu tıklandı");
                                        }
                                        
                                        await Task.Delay(15000); // Excel indirme işlemini bekle
                                        _logger.LogInformation("Raporla butonu tıklandı ve Excel dosyası indiriliyor...");
                                    }
                                    else
                                    {
                                        _logger.LogWarning("Raporla butonu bulunamadı!");
                                    }
                                }
                                else
                                {
                                    _logger.LogError("JavaScript ile Excel butonu bulunamadı!");
                                }
                            }
                        }
                    }
                    catch (Exception jsEx)
                    {
                        _logger.LogError($"JavaScript Excel arama hatası: {jsEx.Message}");
                    }
                }
                
                // Hedef: 'e' ikonunun iki SAĞINDAKI Excel ikonuna tıklamak (gerekirse)
                try
                {
                    _logger.LogInformation("Özel hedef: 'e' ikonuna göre Excel (iki sağındaki) tıklanıyor...");

                    var relativeClickScript = @"
                        function tryClick(target){
                            if(!target) return false;
                            try{ target.click(); return true; }catch(e){ return false; }
                        }
                        var imgs = Array.from(document.querySelectorAll('img'));
                        function isExchange(img){
                            var s = (img && img.src || '').toLowerCase();
                            return s.includes('exchange.png') || s.endsWith('/exchange.png');
                        }
                        var eImg = imgs.find(isExchange);
                        if(!eImg){
                            // Bazı sayfalarda src farklı olabilir: 'ex' benzeri - yine de sınırlı eşleşme dene
                            eImg = imgs.find(function(img){
                                var s = (img && img.src || '').toLowerCase();
                                return s.includes('/sistem/resimler/exchange');
                            });
                        }
                        if(eImg){
                            var container = eImg.parentElement || document.body;
                            var groupImgs = Array.from(container.querySelectorAll('img'));
                            var idx = groupImgs.indexOf(eImg);
                            // Öncelik: iki SAĞ (kullanıcı isteği)
                            if(idx >= 0 && idx + 2 < groupImgs.length){
                                if(tryClick(groupImgs[idx + 2])){
                                    return 'clicked_right:' + (groupImgs[idx+2].src || '');
                                }
                            }
                            // Alternatif: iki SOL (bazı sayfalarda ikon sırası farklı olabiliyor)
                            if(idx >= 2){
                                if(tryClick(groupImgs[idx - 2])){
                                    return 'clicked_left:' + (groupImgs[idx-2].src || '');
                                }
                            }
                            // Son çare: tüm img listesinde eImg indexine göre dene
                            var globalIdx = imgs.indexOf(eImg);
                            if(globalIdx >= 0 && globalIdx + 2 < imgs.length){
                                if(tryClick(imgs[globalIdx + 2])){
                                    return 'clicked_global_right:' + (imgs[globalIdx+2].src || '');
                                }
                            }
                            if(globalIdx >= 2){
                                if(tryClick(imgs[globalIdx - 2])){
                                    return 'clicked_global_left:' + (imgs[globalIdx-2].src || '');
                                }
                            }
                            return 'e_found_but_no_neighbor';
                        }
                        return 'e_not_found';
                    ";

                    var relativeClickResult = ((IJavaScriptExecutor)driver).ExecuteScript(relativeClickScript)?.ToString() ?? string.Empty;
                    _logger.LogInformation($"E ikonuna göre Excel tıklama sonucu: {relativeClickResult}");

                    if (!string.IsNullOrWhiteSpace(relativeClickResult) && relativeClickResult.StartsWith("clicked"))
                    {
                        await Task.Delay(2000);
                        // Eşleşme başarılıysa kısa bekleme
                        await Task.Delay(2000);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Özel hedef akışında hata: {ex.Message}");
                }

                // Eğer img veya a elementlerinde Excel butonu bulunduysa, tıkla (Raporla zaten önce basıldı)
                if (excelButton != null)
                {
                    try
                    {
                        _logger.LogInformation("Excel butonu bulundu. Export tıklanıyor...");

                        // Excel'i tıkla (stale element için yeniden dene)
                        var clicked = false;
                        for (var i = 0; i < 3 && !clicked; i++)
                        {
                        try
                        {
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", excelButton);
                                clicked = true;
                                break;
                            }
                            catch (StaleElementReferenceException)
                            {
                                _logger.LogWarning("Excel elementi bayatladı, yeniden bulunacak (deneme {i+1})");
                                try
                                {
                                    excelButton = driver.FindElements(By.TagName("img")).FirstOrDefault(x =>
                                    {
                                        var src = x.GetAttribute("src") ?? string.Empty;
                                        return src.Contains("/Raporlar/10.gif") || src.Contains("/Raporlar/11.gif") || src.Contains("/Raporlar/12.gif") || src.Contains("/Raporlar/13.gif");
                                    });
                            }
                            catch { }
                        }
                            catch (Exception jsClickEx)
                            {
                                _logger.LogWarning($"Excel JS tıklama hatası: {jsClickEx.Message}. Normal tıklama denenecek");
                                try { excelButton?.Click(); clicked = true; } catch { }
                            }
                        }

                        await Task.Delay(3000);
                    }
                    catch (Exception clickEx)
                    {
                        _logger.LogError($"Excel/Raporla tıklama hatası: {clickEx.Message}");
                    }
                }
                
                // Son çare: Kullanıcının belirttiği pozisyona göre tıklama
                if (excelButton == null)
                {
                    _logger.LogInformation("Son çare: Kullanıcının belirttiği pozisyona göre Excel butonu aranıyor...");
                    
                    try
                    {
                        // E harfi ikonunu bul ve onun 2 solundaki elementi tıkla
                        var fallbackScript = @"
                            // E harfi ikonunu bul
                            var eIcon = null;
                            var allImgs = document.querySelectorAll('img');
                            
                            for (var i = 0; i < allImgs.length; i++) {
                                var img = allImgs[i];
                                var src = img.src || '';
                                var title = img.title || '';
                                var alt = img.alt || '';
                                
                                // E harfi ikonu olup olmadığını kontrol et
                                if (src.includes('e') && (src.includes('.png') || src.includes('.gif')) ||
                                    title.includes('e') || alt.includes('e')) {
                                    eIcon = img;
                                    console.log('E harfi ikonu bulundu:', src);
                                    break;
                                }
                            }
                            
                            if (eIcon) {
                                // E harfinin parent elementini bul
                                var parent = eIcon.parentElement;
                                if (parent) {
                                    var siblings = parent.children;
                                    var eIndex = -1;
                                    
                                    // E harfinin index'ini bul
                                    for (var i = 0; i < siblings.length; i++) {
                                        if (siblings[i] === eIcon) {
                                            eIndex = i;
                                            break;
                                        }
                                    }
                                    
                                    console.log('E harfi index:', eIndex);
                                    
                                    // E harfinin 2 solundaki elementi tıkla
                                    if (eIndex >= 2) {
                                        var targetElement = siblings[eIndex - 2];
                                        console.log('Hedef element:', targetElement.tagName, targetElement.src || targetElement.href);
                                        targetElement.click();
                                        return 'clicked element at index ' + (eIndex - 2);
                                    } else {
                                        return 'E harfi index çok küçük: ' + eIndex;
                                    }
                                } else {
                                    return 'E harfi parent bulunamadı';
                                }
                            } else {
                                return 'E harfi ikonu bulunamadı';
                            }
                        ";
                        
                        var fallbackResult = ((IJavaScriptExecutor)driver).ExecuteScript(fallbackScript);
                        _logger.LogInformation($"Fallback Excel tıklama sonucu: {fallbackResult}");
                        
                        if (fallbackResult != null && fallbackResult.ToString().Contains("clicked"))
                        {
                            _logger.LogInformation("Fallback yöntemi ile Excel butonu tıklandı");
                            await Task.Delay(3000);
                            
                            // Şimdi Raporla butonuna bas
                            IWebElement reportButton = null;
                            var reportButtonSelectors = new[]
                            {
                                By.Name("ctl00$CPH$AsisButton1$AsisButton1_innerButton"),
                                By.Id("ctl00_CPH_AsisButton1_AsisButton1_innerButton"),
                                By.CssSelector("input[name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']"),
                                By.XPath("//input[@name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']"),
                                By.XPath("//input[@value='Raporla']"),
                                By.XPath("//button[contains(text(), 'Raporla')]"),
                                By.CssSelector("input[value='Raporla']"),
                                By.Name("ctl00$ContentPlaceHolder1$btnRaporla"),
                                By.Id("ctl00_ContentPlaceHolder1_btnRaporla"),
                                By.XPath("//input[@type='submit' and contains(@value, 'Rapor')]")
                            };
                            
                            foreach (var selector in reportButtonSelectors)
                            {
                                try
                                {
                                    reportButton = driver.FindElement(selector);
                                    _logger.LogInformation($"Raporla butonu bulundu: {selector}");
                                    break;
                                }
                                catch { }
                            }
                            
                            if (reportButton != null)
                            {
                                try
                                {
                                    // JavaScript ile tıklama dene
                                    ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", reportButton);
                                    _logger.LogInformation("JavaScript ile Raporla butonu tıklandı");
                                }
                                catch (Exception jsEx)
                                {
                                    _logger.LogWarning($"JavaScript tıklama başarısız: {jsEx.Message}. Normal tıklama deneniyor...");
                                    reportButton.Click();
                                    _logger.LogInformation("Normal Raporla butonu tıklandı");
                                }
                                
                                await Task.Delay(15000); // Excel indirme işlemini bekle
                                _logger.LogInformation("Raporla butonu tıklandı ve Excel dosyası indiriliyor...");
                            }
                            else
                            {
                                _logger.LogWarning("Raporla butonu bulunamadı!");
                            }
                        }
                        else
                        {
                            _logger.LogError("Fallback yöntemi ile Excel butonu bulunamadı!");
                        }
                    }
                    catch (Exception fallbackEx)
                    {
                        _logger.LogError($"Fallback Excel arama hatası: {fallbackEx.Message}");
                    }
                }
                
                // En son çare: Doğrudan export butonlarını tıkla
                if (excelButton == null)
                {
                    _logger.LogInformation("En son çare: Doğrudan export butonlarını tıklama deneniyor...");
                    
                    try
                    {
                        // Doğrudan export butonlarını tıkla
                        var directClickScript = @"
                            // Export butonlarını bul ve tıkla
                            var exportButtons = document.querySelectorAll('img[src*=""10.gif""], img[src*=""11.gif""], img[src*=""12.gif""], img[src*=""13.gif""]');
                            if (exportButtons.length > 0) {
                                console.log('Export butonu bulundu:', exportButtons[0].src);
                                exportButtons[0].click();
                                return 'export button clicked';
                            }
                            
                            // Alternatif olarak tüm küçük img elementlerini tıkla
                            var smallImages = document.querySelectorAll('img[width=""16""], img[height=""16""]');
                            if (smallImages.length > 0) {
                                console.log('Küçük img elementi bulundu:', smallImages[0].src);
                                smallImages[0].click();
                                return 'small image clicked';
                            }
                            
                            return 'no export buttons found';
                        ";
                        
                        var directResult = ((IJavaScriptExecutor)driver).ExecuteScript(directClickScript);
                        _logger.LogInformation($"Doğrudan export tıklama sonucu: {directResult}");
                        
                        if (directResult != null && directResult.ToString().Contains("clicked"))
                        {
                            _logger.LogInformation("Doğrudan export butonu tıklandı");
                            await Task.Delay(3000);
                            
                            // Şimdi Raporla butonuna bas
                            IWebElement reportButton = null;
                            var reportButtonSelectors = new[]
                            {
                                By.Name("ctl00$CPH$AsisButton1$AsisButton1_innerButton"),
                                By.Id("ctl00_CPH_AsisButton1_AsisButton1_innerButton"),
                                By.CssSelector("input[name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']"),
                                By.XPath("//input[@name='ctl00$CPH$AsisButton1$AsisButton1_innerButton']"),
                                By.XPath("//input[@value='Raporla']"),
                                By.XPath("//button[contains(text(), 'Raporla')]"),
                                By.CssSelector("input[value='Raporla']"),
                                By.Name("ctl00$ContentPlaceHolder1$btnRaporla"),
                                By.Id("ctl00_ContentPlaceHolder1_btnRaporla"),
                                By.XPath("//input[@type='submit' and contains(@value, 'Rapor')]")
                            };
                            
                            foreach (var selector in reportButtonSelectors)
                            {
                                try
                                {
                                    reportButton = driver.FindElement(selector);
                                    _logger.LogInformation($"Raporla butonu bulundu: {selector}");
                                    break;
                                }
                                catch { }
                            }
                            
                            if (reportButton != null)
                            {
                                try
                                {
                                    // JavaScript ile tıklama dene
                                    ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", reportButton);
                                    _logger.LogInformation("JavaScript ile Raporla butonu tıklandı");
                                }
                                catch (Exception jsEx)
                                {
                                    _logger.LogWarning($"JavaScript tıklama başarısız: {jsEx.Message}. Normal tıklama deneniyor...");
                                    reportButton.Click();
                                    _logger.LogInformation("Normal Raporla butonu tıklandı");
                                }
                                
                                await Task.Delay(15000); // Excel indirme işlemini bekle
                                _logger.LogInformation("Raporla butonu tıklandı ve Excel dosyası indiriliyor...");
                            }
                            else
                            {
                                _logger.LogWarning("Raporla butonu bulunamadı!");
                            }
                        }
                        else
                        {
                            _logger.LogError("Doğrudan export butonu bulunamadı!");
                        }
                    }
                    catch (Exception directEx)
                    {
                        _logger.LogError($"Doğrudan export arama hatası: {directEx.Message}");
                    }
                }
                
                _logger.LogInformation("Tarih filtreleri ayarlandı. İndirilen dosya kontrol ediliyor...");
                
                // Excel/CSV export tamamlandı. İndirilen dosya kontrol ediliyor...
                _logger.LogInformation("Excel/CSV export tamamlandı. İndirilen dosya kontrol ediliyor...");
                
                // İndirilen dosyayı kontrol et
                var userDownloadPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                var driverDownloadPath = Path.Combine(Directory.GetCurrentDirectory(), "Data", "Downloads");

                // Her iki klasörde de .xlsx/.xls/.csv ya da .crdownload dosyasını bekle (max 90sn)
                DateTime waitUntil = DateTime.Now.AddSeconds(90);
                string? finalDownloadedFile = null;

                while (DateTime.Now < waitUntil)
                {
                    try
                    {
                        var candidates = new List<string>();
                        if (Directory.Exists(userDownloadPath))
                        {
                            candidates.AddRange(Directory.GetFiles(userDownloadPath, "*.xlsx"));
                            candidates.AddRange(Directory.GetFiles(userDownloadPath, "*.xls"));
                            candidates.AddRange(Directory.GetFiles(userDownloadPath, "*.csv"));
                            candidates.AddRange(Directory.GetFiles(userDownloadPath, "*.crdownload"));
                        }
                        if (Directory.Exists(driverDownloadPath))
                        {
                            candidates.AddRange(Directory.GetFiles(driverDownloadPath, "*.xlsx"));
                            candidates.AddRange(Directory.GetFiles(driverDownloadPath, "*.xls"));
                            candidates.AddRange(Directory.GetFiles(driverDownloadPath, "*.csv"));
                            candidates.AddRange(Directory.GetFiles(driverDownloadPath, "*.crdownload"));
                        }

                        candidates = candidates
                            .OrderByDescending(f => File.GetLastWriteTime(f))
                            .ToList();

                        if (candidates.Any())
                        {
                            var latest = candidates.First();
                            // Eğer .crdownload ise bitmesini bekle
                            if (latest.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase))
                            {
                                _logger.LogInformation($"İndirme devam ediyor (.crdownload): {latest}");
                            }
                            else
                            {
                                finalDownloadedFile = latest;
                                break;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"İndirme kontrolü sırasında hata: {ex.Message}");
                    }

                    await Task.Delay(1000);
                }

                if (!string.IsNullOrEmpty(finalDownloadedFile))
                {
                    _logger.LogInformation($"İndirilen dosya bulundu: {finalDownloadedFile}");
                    
                    // Dosyayı proje klasörüne kopyala
                    var ext = Path.GetExtension(finalDownloadedFile);
                    if (string.IsNullOrWhiteSpace(ext)) ext = ".xlsx";
                        var fileName = $"{outputPrefix}_{startDate:yyyyMMdd}_{endDate:yyyyMMdd}{ext}";
                    var targetPath = Path.Combine("Data", "ScrapedFiles", fileName);
                    
                    // Klasör yoksa oluştur
                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath)!);
                    
                    File.Copy(finalDownloadedFile, targetPath, true);
                    _logger.LogInformation($"Dosya kopyalandı: {targetPath}");
                    
                    return (true, "Veri başarıyla çekildi", fileName);
                }

                    _logger.LogWarning("İndirilen dosya bulunamadı!");
                    return (false, "İndirilen dosya bulunamadı", "");
            }
            catch (Exception ex)
            {
                _logger.LogError($"Web scraping hatası: {ex.Message}");
                return (false, $"Web scraping hatası: {ex.Message}", "");
            }
            finally
            {
                try
                {
                    driver?.Quit();
                }
                catch (Exception ex)
                {
                    _logger.LogError($"Driver kapatma hatası: {ex.Message}");
                }
            }
        }
    }
}