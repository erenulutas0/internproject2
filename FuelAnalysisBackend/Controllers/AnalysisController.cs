using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using FuelAnalysisBackend.Services;
using FuelAnalysisBackend.Models;
using System.Diagnostics;
using System.Text;

namespace FuelAnalysisBackend.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    // [Authorize] // Geçici olarak authentication'ı devre dışı bırakıyoruz
    public class AnalysisController : ControllerBase
    {
        private readonly IAnalysisService _analysisService;
        private readonly IWebScrapingService _webScrapingService;
        private static bool _isWebScrapingRunning = false;
        private static DateTime? _lastWebScrapingTime = null;
        private static string? _lastScrapedFile = null;
        private static string? _lastWebScrapingError = null;

        public AnalysisController(IAnalysisService analysisService, IWebScrapingService webScrapingService)
        {
            _analysisService = analysisService;
            _webScrapingService = webScrapingService;
        }

        [HttpPost("run-python-analysis")]
        public async Task<IActionResult> RunPythonAnalysis()
        {
            try
            {
                var result = await _analysisService.RunPythonAnalysisAsync();
                return Ok(new { 
                    success = true, 
                    message = "Python analizi başarıyla çalıştırıldı",
                    output = result.output,
                    error = result.error,
                    excelGenerated = result.excelGenerated
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Python analizi çalıştırılırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpPost("run-dynamic-analysis")]
        public async Task<IActionResult> RunDynamicAnalysis([FromBody] DynamicAnalysisRequest request)
        {
            try
            {
                if (request.StartDate >= request.EndDate)
                {
                    return BadRequest(new { 
                        success = false, 
                        message = "Başlangıç tarihi bitiş tarihinden önce olmalıdır" 
                    });
                }

                var result = await _analysisService.RunDynamicAnalysisAsync(request.StartDate, request.EndDate);
                
                if (result.success)
                {
                    return Ok(new { 
                        success = true, 
                        message = result.message,
                        result = result.result
                    });
                }
                else
                {
                    return BadRequest(new { 
                        success = false, 
                        message = result.message,
                        error = result.error
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Dinamik analiz çalıştırılırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpPost("run-web-scraping")]
        public async Task<IActionResult> RunWebScraping([FromBody] WebScrapingRequest request)
        {
            try
            {
                if (_isWebScrapingRunning)
                {
                    return BadRequest(new { 
                        success = false, 
                        message = "Web scraping işlemi zaten çalışıyor" 
                    });
                }

                if (request.StartDate >= request.EndDate)
                {
                    return BadRequest(new { 
                        success = false, 
                        message = "Başlangıç tarihi bitiş tarihinden önce olmalıdır" 
                    });
                }

                _isWebScrapingRunning = true;
                _lastWebScrapingError = null;

                try
                {
                    var result = await _webScrapingService.ScrapeFiloSatisDataAsync(request.StartDate, request.EndDate);
                    
                    _lastWebScrapingTime = DateTime.Now;
                    
                    if (result.success)
                    {
                        _lastScrapedFile = result.data;
                        return Ok(new { 
                            success = true, 
                            message = result.message,
                            data = result.data
                        });
                    }
                    else
                    {
                        _lastWebScrapingError = result.message;
                        return BadRequest(new { 
                            success = false, 
                            message = result.message
                        });
                    }
                }
                finally
                {
                    _isWebScrapingRunning = false;
                }
            }
            catch (Exception ex)
            {
                _isWebScrapingRunning = false;
                _lastWebScrapingError = ex.Message;
                return StatusCode(500, new { 
                    success = false, 
                    message = "Web scraping çalıştırılırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpPost("run-010l-analysis")]
        public async Task<IActionResult> Run010LAnalysis([FromBody] WebScrapingRequest request)
        {
            try
            {
                if (request.StartDate >= request.EndDate)
                {
                    return BadRequest(new {
                        success = false,
                        message = "Başlangıç tarihi bitiş tarihinden önce olmalıdır"
                    });
                }

                var result = await _analysisService.Run010LAnalysisAsync(request.StartDate, request.EndDate);

                if (!result.success)
                {
                    return BadRequest(new { success = false, message = result.message, error = result.error });
                }

                return Ok(new { success = true, message = result.message, fileName = result.outputFile, startDate = request.StartDate, endDate = request.EndDate });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "0-10L analizi çalıştırılırken hata oluştu", error = ex.Message });
            }
        }

        [HttpPost("run-mukerrer-analysis")]
        public async Task<IActionResult> RunMukerrer([FromBody] WebScrapingRequest request)
        {
            try
            {
                if (request.StartDate >= request.EndDate)
                {
                    return BadRequest(new {
                        success = false,
                        message = "Başlangıç tarihi bitiş tarihinden önce olmalıdır"
                    });
                }

                var result = await _analysisService.RunMukerrerReportAsync(request.StartDate, request.EndDate);

                if (!result.success)
                {
                    return BadRequest(new { success = false, message = result.message, error = result.error });
                }

                return Ok(new { success = true, message = result.message, fileName = result.outputFile, startDate = request.StartDate, endDate = request.EndDate });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Mükerrer raporu çalıştırılırken hata oluştu", error = ex.Message });
            }
        }

        [HttpPost("run-arac-satis-analysis")]
        public async Task<IActionResult> RunAracSatis([FromBody] WebScrapingRequest request)
        {
            try
            {
                if (request.StartDate >= request.EndDate)
                    return BadRequest(new { success = false, message = "Başlangıç tarihi bitişten küçük olmalı" });

                var res = await _analysisService.RunAracSatisReportAsync(request.StartDate, request.EndDate);
                if (!res.success) return BadRequest(new { success = false, message = res.message, error = res.error });
                return Ok(new { success = true, message = res.message, fileName = res.outputFile, startDate = request.StartDate, endDate = request.EndDate });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Araç Satış analiz hatası", error = ex.Message });
            }
        }

        [HttpPost("run-combined-analysis")]
        public async Task<IActionResult> RunCombined([FromBody] WebScrapingRequest request)
        {
            try
            {
                if (request.StartDate >= request.EndDate)
                    return BadRequest(new { success = false, message = "Başlangıç tarihi bitişten küçük olmalı" });
                var res = await _analysisService.RunMukerrerAracSatisCombinedAsync(request.StartDate, request.EndDate);
                if (!res.success) return BadRequest(new { success = false, message = res.message, error = res.error });
                return Ok(new { success = true, message = res.message, fileName = res.outputFile });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Kombine analiz hatası", error = ex.Message });
            }
        }

        [HttpPost("run-litre-range-analysis")]
        public async Task<IActionResult> RunLitreRange([FromBody] LitreRangeRequest request)
        {
            try
            {
                if (request.StartDate >= request.EndDate)
                    return BadRequest(new { success = false, message = "Başlangıç tarihi bitişten küçük olmalı" });
                if (request.MinLitre < 0 || request.MaxLitre <= 0 || request.MinLitre >= request.MaxLitre)
                    return BadRequest(new { success = false, message = "Litre aralığı (min < max) ve pozitif olmalı" });

                var res = await _analysisService.RunLitreRangeAnalysisAsync(request.StartDate, request.EndDate, request.MinLitre, request.MaxLitre);
                if (!res.success) return BadRequest(new { success = false, message = res.message, error = res.error });
                return Ok(new { success = true, message = res.message, fileName = res.outputFile, startDate = request.StartDate, endDate = request.EndDate, min = request.MinLitre, max = request.MaxLitre });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Litre aralığı analizi hatası", error = ex.Message });
            }
        }

        [HttpGet("latest-litre-range-data")]
        public async Task<IActionResult> GetLatestLitreRangeData([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? fileName = null)
        {
            try
            {
                var result = await _analysisService.GetLatestLitreRangeDataAsync(fileName);
                if (!result.success)
                    return Ok(new { success = false, message = result.message, data = new List<object>(), pagination = new { currentPage = page, pageSize = pageSize, totalCount = 0, totalPages = 0 } });

                var totalCount = result.data.Count;
                var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
                var startIndex = (page - 1) * pageSize;
                var paginatedData = result.data.Skip(startIndex).Take(pageSize).ToList();

                return Ok(new { success = true, data = paginatedData, pagination = new { currentPage = page, pageSize = pageSize, totalCount, totalPages } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Veri alınırken hata oluştu", error = ex.Message });
            }
        }

        [HttpGet("latest-tank-status-data")]
        public async Task<IActionResult> GetLatestTankStatusData([FromQuery] int page = 1, [FromQuery] int pageSize = 50, [FromQuery] string? fileName = null)
        {
            try
            {
                var result = await _analysisService.GetLatestTankStatusDataAsync(fileName);
                if (!result.success)
                    return Ok(new { success = false, message = result.message, data = new List<object>(), pagination = new { currentPage = page, pageSize, totalCount = 0, totalPages = 0 } });

                var totalCount = result.data.Count;
                var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
                var startIndex = (page - 1) * pageSize;
                var pageData = result.data.Skip(startIndex).Take(pageSize).ToList();
                return Ok(new { success = true, data = pageData, pagination = new { currentPage = page, pageSize, totalCount, totalPages } });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Tank verisi alınırken hata", error = ex.Message });
            }
        }

        [HttpGet("download-010l/{fileName}")]
        public async Task<IActionResult> Download010L(string fileName)
        {
            try
            {
                var currentDir = Directory.GetCurrentDirectory();
                var dataDir = Path.Combine(currentDir, "Data", "ScrapedFiles");
                var filePath = Path.Combine(dataDir, fileName);

                if (!System.IO.File.Exists(filePath))
                {
                    return NotFound(new { success = false, message = "Dosya bulunamadı" });
                }

                var fileBytes = await System.IO.File.ReadAllBytesAsync(filePath);
                return new Microsoft.AspNetCore.Mvc.FileContentResult(fileBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet") { FileDownloadName = fileName };
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Dosya indirme sırasında hata oluştu", error = ex.Message });
            }
        }

        [HttpGet("web-scraping-status")]
        public IActionResult GetWebScrapingStatus()
        {
            try
            {
                return Ok(new
                {
                    isRunning = _isWebScrapingRunning,
                    lastScrapingTime = _lastWebScrapingTime?.ToString("yyyy-MM-dd HH:mm:ss"),
                    lastScrapedFile = _lastScrapedFile,
                    error = _lastWebScrapingError
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Durum kontrolü sırasında hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpPost("run-tank-status-scrape")]
        public async Task<IActionResult> RunTankStatusScrape()
        {
            try
            {
                if (_isWebScrapingRunning)
                    return BadRequest(new { success = false, message = "Web scraping işlemi zaten çalışıyor" });

                _isWebScrapingRunning = true;
                _lastWebScrapingError = null;
                try
                {
                    var res = await _webScrapingService.ScrapeTankStatusReportAsync();
                    _lastWebScrapingTime = DateTime.Now;
                    if (!res.success) { _lastWebScrapingError = res.message; return BadRequest(new { success = false, message = res.message }); }
                    _lastScrapedFile = res.data;
                    return Ok(new { success = true, message = res.message, fileName = res.data });
                }
                finally { _isWebScrapingRunning = false; }
            }
            catch (Exception ex)
            {
                _isWebScrapingRunning = false;
                return StatusCode(500, new { success = false, message = "Tank durumu scraping hatası", error = ex.Message });
            }
        }

        [HttpGet("scraped-file-content/{fileName}")]
        public async Task<IActionResult> GetScrapedFileContent(string fileName)
        {
            try
            {
                var currentDir = Directory.GetCurrentDirectory();
                var dataDir = Path.Combine(currentDir, "Data", "ScrapedFiles");
                var filePath = Path.Combine(dataDir, fileName);

                // .crdownload uzantılı dosyaları kontrol et
                if (fileName.EndsWith(".crdownload"))
                {
                    var completedFileName = fileName.Replace(".crdownload", ".xlsx");
                    var completedFilePath = Path.Combine(dataDir, completedFileName);
                    
                    if (System.IO.File.Exists(completedFilePath))
                    {
                        filePath = completedFilePath;
                        fileName = completedFileName;
                    }
                    else if (System.IO.File.Exists(filePath))
                    {
                        // .crdownload dosyası varsa onu kullan
                    }
                    else
                    {
                        return BadRequest(new { 
                            success = false, 
                            message = "Dosya bulunamadı" 
                        });
                    }
                }

                if (!System.IO.File.Exists(filePath))
                {
                    return NotFound(new { 
                        success = false, 
                        message = "Dosya bulunamadı" 
                    });
                }

                var fileInfo = new System.IO.FileInfo(filePath);
                var isExcelFile = fileName.EndsWith(".xlsx") || fileName.EndsWith(".xls") || fileName.EndsWith(".crdownload");
                
                if (isExcelFile)
                {
                    // Excel dosyaları için binary içerik döndürme
                    return Ok(new
                    {
                        success = true,
                        fileName = fileName.Replace(".crdownload", ".xlsx"),
                        fileSize = fileInfo.Length,
                        lastModified = fileInfo.LastWriteTime,
                        content = "Excel dosyası - İndirmek için 'İndir' butonunu kullanın",
                        contentType = "excel",
                        isExcel = true
                    });
                }
                else
                {
                    // CSV dosyaları için text içerik
                    var fileContent = await System.IO.File.ReadAllTextAsync(filePath);
                    
                    return Ok(new
                    {
                        success = true,
                        fileName = fileName.Replace(".crdownload", ".xlsx"),
                        fileSize = fileInfo.Length,
                        lastModified = fileInfo.LastWriteTime,
                        content = fileContent,
                        contentType = "csv",
                        isExcel = false
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Dosya içeriği okunurken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("download-scraped-file/{fileName}")]
        public async Task<IActionResult> DownloadScrapedFile(string fileName)
        {
            try
            {
                var currentDir = Directory.GetCurrentDirectory();
                var dataDir = Path.Combine(currentDir, "Data", "ScrapedFiles");
                var filePath = Path.Combine(dataDir, fileName);

                // .crdownload uzantılı dosyaları kontrol et
                if (fileName.EndsWith(".crdownload"))
                {
                    var completedFileName = fileName.Replace(".crdownload", ".xlsx");
                    var completedFilePath = Path.Combine(dataDir, completedFileName);
                    
                    if (System.IO.File.Exists(completedFilePath))
                    {
                        filePath = completedFilePath;
                        fileName = completedFileName;
                    }
                    else if (System.IO.File.Exists(filePath))
                    {
                        // .crdownload dosyası varsa onu kullan
                        // Dosya henüz tamamlanmamış olabilir ama içerik var
                    }
                    else
                    {
                        return BadRequest(new { 
                            success = false, 
                            message = "Dosya bulunamadı" 
                        });
                    }
                }

                if (!System.IO.File.Exists(filePath))
                {
                    return NotFound(new { 
                        success = false, 
                        message = "Dosya bulunamadı" 
                    });
                }

                var fileBytes = await System.IO.File.ReadAllBytesAsync(filePath);
                
                // Dosya uzantısına göre content type belirle
                string contentType;
                if (fileName.EndsWith(".xlsx") || fileName.EndsWith(".xls"))
                {
                    contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                }
                else if (fileName.EndsWith(".csv"))
                {
                    contentType = "text/csv";
                }
                else if (fileName.EndsWith(".crdownload"))
                {
                    // .crdownload dosyaları genellikle Excel dosyalarıdır
                    contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
                }
                else
                {
                    contentType = "application/octet-stream";
                }
                
                return new Microsoft.AspNetCore.Mvc.FileContentResult(fileBytes, contentType) { FileDownloadName = fileName.Replace(".crdownload", ".xlsx") };
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Dosya indirme sırasında hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("python-analysis-status")]
        public IActionResult GetPythonAnalysisStatus()
        {
            try
            {
                var status = _analysisService.GetPythonAnalysisStatusAsync();
                return Ok(status);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Durum kontrolü sırasında hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("latest-excel-data")]
        public async Task<IActionResult> GetLatestExcelData([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? fileName = null)
        {
            try
            {
                var result = await _analysisService.GetLatestExcelDataAsync(fileName);
                
                // Başarısız olsa bile 200 dön, frontend catch'e düşmesin
                if (!result.success)
                {
                    return Ok(new { success = false, message = result.message, data = new List<object>(), pagination = new { currentPage = page, pageSize = pageSize, totalCount = 0, totalPages = 0 } });
                }

                // Pagination hesapla
                var totalCount = result.data.Count;
                var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
                var startIndex = (page - 1) * pageSize;
                var endIndex = Math.Min(startIndex + pageSize, totalCount);
                var paginatedData = result.data.Skip(startIndex).Take(pageSize).ToList();

                return Ok(new
                {
                    success = true,
                    data = paginatedData,
                    pagination = new
                    {
                        currentPage = page,
                        pageSize = pageSize,
                        totalCount = totalCount,
                        totalPages = totalPages
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Veri alınırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("latest-mukerrer-data")]
        public async Task<IActionResult> GetLatestMukerrerData([FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] string? fileName = null)
        {
            try
            {
                var result = await _analysisService.GetLatestMukerrerDataAsync(fileName);
                if (!result.success)
                {
                    return Ok(new { success = false, message = result.message, data = new List<object>(), pagination = new { currentPage = page, pageSize = pageSize, totalCount = 0, totalPages = 0 } });
                }

                var totalCount = result.data.Count;
                var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
                var startIndex = (page - 1) * pageSize;
                var paginatedData = result.data.Skip(startIndex).Take(pageSize).ToList();

                return Ok(new
                {
                    success = true,
                    data = paginatedData,
                    pagination = new { currentPage = page, pageSize = pageSize, totalCount, totalPages }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = "Veri alınırken hata oluştu", error = ex.Message });
            }
        }

        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary()
        {
            try
            {
                var summary = await _analysisService.GetAnalysisSummaryAsync();
                return Ok(summary);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Özet alınırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("data")]
        public async Task<IActionResult> GetData()
        {
            try
            {
                var data = await _analysisService.GetAnalysisDataAsync();
                return Ok(data);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Veri alınırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("suspicious-vehicles")]
        public async Task<IActionResult> GetSuspiciousVehicles()
        {
            try
            {
                var vehicles = await _analysisService.GetSupheliAraclarAsync();
                return Ok(vehicles);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Şüpheli araçlar alınırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("station-analysis")]
        public async Task<IActionResult> GetStationAnalysis()
        {
            try
            {
                var stations = await _analysisService.GetIstasyonAnalizleriAsync();
                return Ok(stations);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "İstasyon analizleri alınırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("excel-data")]
        public async Task<IActionResult> GetExcelData([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            try
            {
                var result = await _analysisService.GetExcelDataAsync();
                
                if (result.success)
                {
                    // Pagination hesapla
                    var totalCount = result.data.Count;
                    var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);
                    var startIndex = (page - 1) * pageSize;
                    var endIndex = Math.Min(startIndex + pageSize, totalCount);
                    var paginatedData = result.data.Skip(startIndex).Take(pageSize).ToList();

                    return Ok(new
                    {
                        success = true,
                        data = paginatedData,
                        pagination = new
                        {
                            currentPage = page,
                            pageSize = pageSize,
                            totalCount = totalCount,
                            totalPages = totalPages
                        }
                    });
                }
                else
                {
                    return BadRequest(new { 
                        success = false, 
                        message = result.message 
                    });
                }
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Excel verisi alınırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("report")]
        public async Task<IActionResult> GetReport()
        {
            try
            {
                var reportContent = await _analysisService.GetReportContentAsync();
                return Ok(new { 
                    success = true, 
                    content = reportContent 
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Rapor alınırken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("download-excel")]
        public async Task<IActionResult> DownloadExcel()
        {
            try
            {
                var result = await _analysisService.GetExcelDataAsync();
                
                if (!result.success)
                {
                    return BadRequest(new { 
                        success = false, 
                        message = result.message 
                    });
                }

                var excelBytes = await _analysisService.GenerateExcelFileAsync(result.data);
                
                return new Microsoft.AspNetCore.Mvc.FileContentResult(excelBytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet") { FileDownloadName = "fuel_analysis.xlsx" };
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "Excel dosyası oluşturulurken hata oluştu", 
                    error = ex.Message 
                });
            }
        }

        [HttpGet("download-csv")]
        public async Task<IActionResult> DownloadCsv()
        {
            try
            {
                var result = await _analysisService.GetExcelDataAsync();
                
                if (!result.success)
                {
                    return BadRequest(new { 
                        success = false, 
                        message = result.message 
                    });
                }

                var csvContent = await _analysisService.GenerateCsvContentAsync(result.data);
                var csvBytes = Encoding.UTF8.GetBytes(csvContent);
                
                return new Microsoft.AspNetCore.Mvc.FileContentResult(csvBytes, "text/csv") { FileDownloadName = "fuel_analysis.csv" };
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { 
                    success = false, 
                    message = "CSV dosyası oluşturulurken hata oluştu", 
                    error = ex.Message 
                });
            }
        }
    }

    public class DynamicAnalysisRequest
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
    }

    public class WebScrapingRequest
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
    }

    public class LitreRangeRequest
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public decimal MinLitre { get; set; }
        public decimal MaxLitre { get; set; }
    }
} 