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

        public async Task<(bool success, string message, string error, List<object> data)> GetLatestExcelDataAsync()
        {
            try
            {
                // Excel dosyasının yolunu belirle
                var excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "..", "WsqlconnectionAnalysis", "yakit_analiz_sade_new.xlsx");
                
                if (!File.Exists(excelPath))
                {
                    // Alternatif yol dene
                    excelPath = Path.Combine(Directory.GetCurrentDirectory(), "..", "WsqlconnectionAnalysis", "yakit_analiz_sade_new.xlsx");
                    
                    if (!File.Exists(excelPath))
                    {
                        return (false, "Excel dosyası bulunamadı", "Dosya mevcut değil", new List<object>());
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
                        return (false, "Excel dosyasında 'Detaylı_Veri' worksheet bulunamadı", "Worksheet bulunamadı", new List<object>());
                    }

                    var rowCount = worksheet.Dimension?.Rows ?? 0;
                    var colCount = worksheet.Dimension?.Columns ?? 0;

                    Console.WriteLine($"Excel dosyası: {rowCount} satır, {colCount} sütun");

                    // İlk satır başlık, 2. satırdan başla
                    for (int row = 2; row <= rowCount; row++)
                    {
                        try
                        {
                                                    // Excel dosyasındaki sütun yapısına göre ayarla
                        // Python script'inin oluşturduğu sütun sırası: Tarih_Formatted, Plaka, Litre, Tutar, AracRFID
                        var tarih = worksheet.Cells[row, 1].Value?.ToString() ?? "";
                        var plaka = worksheet.Cells[row, 2].Value?.ToString() ?? "";
                        
                        // Litre ve Tutar değerlerini önce double olarak oku
                        double? litreDouble = worksheet.Cells[row, 3].GetValue<double?>();
                        double? tutarDouble = worksheet.Cells[row, 4].GetValue<double?>();

                        decimal litreValue = 0;
                        decimal tutarValue = 0;

                        if (litreDouble.HasValue)
                            litreValue = Convert.ToDecimal(litreDouble.Value);
                        else
                            decimal.TryParse(worksheet.Cells[row, 3].Text.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out litreValue);

                        if (tutarDouble.HasValue)
                            tutarValue = Convert.ToDecimal(tutarDouble.Value);
                        else
                            decimal.TryParse(worksheet.Cells[row, 4].Text.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out tutarValue);
                        
                        // Eğer değer 100'den büyükse ve 1000'den küçükse, 100'e böl (muhtemelen 100 ile çarpılmış)
                        if (litreValue > 100 && litreValue < 1000)
                        {
                            litreValue = litreValue / 100;
                        }
                        
                        if (tutarValue > 100 && tutarValue < 1000)
                        {
                            tutarValue = tutarValue / 100;
                        }
                        
                        // Debug: Raw değerleri kontrol et
                        if (row <= 10)
                        {
                            Console.WriteLine($"  Raw values - Litre: {litreValue} (type: {litreValue.GetType()}), Converted: {litreValue}");
                            Console.WriteLine($"  Raw values - Tutar: {tutarValue} (type: {tutarValue.GetType()}), Converted: {tutarValue}");
                        }
                        
                        var aracRFID = worksheet.Cells[row, 5].Value?.ToString() ?? "";

                            // Boş satırları da dahil et (Python script'inin eklediği ayırıcı satırlar için)

                            // Litre değerini parse et (boş satırlar için 0 kullan)
                            // decimal litreValue = 0; // This line is now redundant as litreValue is declared above
                            // if (litreDecimal.HasValue) // This line is now redundant as litreValue is declared above
                            // {
                            //     litreValue = litreDecimal.Value;
                            // }
                            // else if (!string.IsNullOrWhiteSpace(litre)) // This line is now redundant as litreValue is declared above
                            // {
                            //     if (!decimal.TryParse(litre, NumberStyles.Any, CultureInfo.InvariantCulture, out litreValue))
                            //         continue;
                            // }

                            // Tüm verileri göster (filtreleme kaldırıldı)

                            // Tutar değerini parse et (boş satırlar için 0 kullan)
                            // decimal tutarValue = 0; // This line is now redundant as tutarValue is declared above
                            // if (tutarDecimal.HasValue) // This line is now redundant as tutarValue is declared above
                            // {
                            //     tutarValue = tutarDecimal.Value;
                            // }
                            // else if (!string.IsNullOrWhiteSpace(tutar)) // This line is now redundant as tutarValue is declared above
                            // {
                            //     decimal.TryParse(tutar, NumberStyles.Any, CultureInfo.InvariantCulture, out tutarValue);
                            // }

                            // Debug: Parse edilen değerleri kontrol et
                            if (row <= 10)
                            {
                                Console.WriteLine($"  Parse results - Litre string: '{litreValue}', Parsed: {litreValue}");
                                Console.WriteLine($"  Parse results - Tutar string: '{tutarValue}', Parsed: {tutarValue}");
                            }

                            // Debug: İlk birkaç satırı yazdır
                            if (row <= 10)
                            {
                                Console.WriteLine($"Satır {row}: Tarih={tarih}, Plaka={plaka}, Litre={litreValue} -> {litreValue}, Tutar={tutarValue} -> {tutarValue}");
                                Console.WriteLine($"  Raw Excel values - Litre cell type: {worksheet.Cells[row, 3].GetType()}, Value: {worksheet.Cells[row, 3].Value}");
                                Console.WriteLine($"  Raw Excel values - Tutar cell type: {worksheet.Cells[row, 4].GetType()}, Value: {worksheet.Cells[row, 4].Value}");
                            }

                            // Tarih formatını temizle
                            var temizTarih = tarih;
                            if (tarih.Contains("(Toplam:"))
                            {
                                temizTarih = tarih.Split('(')[0].Trim();
                            }

                            var excelRow = new
                            {
                                Tarih = temizTarih,
                                Plaka = plaka?.Trim() ?? "",
                                Litre = litreValue,
                                Tutar = tutarValue,
                                AracRFID = aracRFID?.Trim() ?? "",
                                IsEmptyRow = string.IsNullOrWhiteSpace(plaka) && litreValue == 0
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
                return (true, "Excel verisi başarıyla okundu", "", excelData);
            }
            catch (Exception ex)
            {
                return (false, "Excel verisi okunurken hata oluştu", ex.Message, new List<object>());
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
                throw new FileNotFoundException($"CSV dosyası bulunamadı: {csvPath}");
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

                            // Tarih formatını temizle
                            var temizTarih = tarih;
                            if (tarih.Contains("(Toplam:"))
                            {
                                temizTarih = tarih.Split('(')[0].Trim();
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