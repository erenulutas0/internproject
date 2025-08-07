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
    }

    public class WebScrapingService : IWebScrapingService
    {
        private readonly ILogger<WebScrapingService> _logger;
        private readonly HttpClient _httpClient;
        private readonly HttpClientHandler _httpClientHandler;
        private readonly CookieContainer _cookieContainer;
        private const string BASE_URL = "http://159.146.21.50:30004/POL/FiloModulu/FiloRaporlari/FiloSatis.aspx";
        private const string LOGIN_URL = "http://159.146.21.50:30004/POL/login.aspx";
        private const string MAIN_URL = "http://159.146.21.50:30004/POL/";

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
                return await ScrapeWithSelenium(startDate, endDate);
            }
            catch (Exception mainEx)
            {
                _logger.LogError(mainEx, "Web scraping sırasında hata oluştu");
                return (false, $"Hata: {mainEx.Message}", "");
            }
        }

        private async Task<(bool success, string message, string data)> ScrapeWithSelenium(DateTime startDate, DateTime endDate)
        {
            IWebDriver driver = null;
            try
            {
                _logger.LogInformation("Selenium ile veri çekme başlatılıyor...");
                
                // Chrome options - caching ve performans ayarları
                var options = new ChromeOptions();
                // options.AddArgument("--headless"); // Headless modu geçici olarak kapat
                options.AddArgument("--no-sandbox");
                options.AddArgument("--disable-dev-shm-usage");
                options.AddArgument("--disable-gpu");
                options.AddArgument("--window-size=1920,1080");
                options.AddArgument("--user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
                options.AddArgument("--disable-blink-features=AutomationControlled");
                options.AddExcludedArgument("enable-automation");
                options.AddAdditionalOption("useAutomationExtension", false);
                
                // Caching sorunlarını çözmek için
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
                
                // Popup'ları otomatik kapat
                options.AddUserProfilePreference("profile.default_content_setting_values.notifications", 2);
                options.AddUserProfilePreference("profile.password_manager_enabled", false);
                options.AddUserProfilePreference("credentials_enable_service", false);
                options.AddUserProfilePreference("profile.default_content_settings.popups", 0);
                
                driver = new ChromeDriver(options);
                var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(60)); // Timeout süresini 60 saniyeye çıkar
                
                _logger.LogInformation("Chrome browser başlatıldı. Login yapılıyor...");
                
                // Önce login yap
                _logger.LogInformation("Login sayfasına gidiliyor...");
                driver.Navigate().GoToUrl(LOGIN_URL);
                await Task.Delay(5000); // Sayfa yüklenme süresini artır
                
                // Sayfanın yüklenmesini bekle
                wait.Until(d => d.FindElement(By.TagName("body")));
                await Task.Delay(3000);
                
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
                
                // JavaScript ile login yap - daha güvenilir yaklaşım
                try
                {
                    _logger.LogInformation("JavaScript ile login deneniyor...");
                    
                    // Önce elementlerin var olup olmadığını kontrol et - farklı alan adlarıyla
                    var usernameExists = ((IJavaScriptExecutor)driver).ExecuteScript("return document.querySelector('input[name=\"ctl00$Robin\"]') !== null;");
                    var passwordExists = ((IJavaScriptExecutor)driver).ExecuteScript("return document.querySelector('input[name=\"ctl00$Robin\"]') !== null;");
                    var buttonExists = ((IJavaScriptExecutor)driver).ExecuteScript("return document.querySelector('input[name=\"ctl00$CPH$btnA2VeriGonder\"]') !== null;");
                    
                    _logger.LogInformation($"Username field exists: {usernameExists}, Password field exists: {passwordExists}, Button exists: {buttonExists}");
                    
                                         if ((bool)usernameExists && (bool)passwordExists && (bool)buttonExists)
                     {
                         var loginScript = @"
                             // Önce alanları temizle
                             var usernameField = document.querySelector('input[name=""ctl00$Robin""]');
                             var passwordField = document.querySelector('input[name=""ctl00$Robin""]');
                             var loginButton = document.querySelector('input[name=""ctl00$CPH$btnA2VeriGonder""]');
                             
                             if (usernameField && passwordField && loginButton) {
                                 usernameField.value = 'test';
                                 passwordField.value = 'test3434';
                                 
                                 // Login butonuna tıkla
                                 loginButton.click();
                                 
                                 console.log('Login işlemi başlatıldı');
                                 return true;
                             } else {
                                 console.log('Form alanları bulunamadı');
                                 return false;
                             }
                         ";
                         
                         var loginResult = ((IJavaScriptExecutor)driver).ExecuteScript(loginScript);
                         _logger.LogInformation($"JavaScript ile login sonucu: {loginResult}");
                         
                         if (loginResult != null && (bool)loginResult)
                         {
                             _logger.LogInformation("JavaScript ile login başarılı");
                         }
                         else
                         {
                             throw new Exception("JavaScript login başarısız");
                         }
                     }
                     else
                     {
                         throw new Exception("Gerekli form alanları bulunamadı");
                     }
                }
                catch (Exception jsLoginEx)
                {
                    _logger.LogWarning($"JavaScript login başarısız: {jsLoginEx.Message}. Manuel login deneniyor...");
                    
                    // Manuel login - daha esnek element bulma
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
                
                await Task.Delay(12000); // Login sonrası bekleme süresini artır
                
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
                
                _logger.LogInformation("Filo Satış sayfasına gidiliyor...");
                
                // Filo Satış sayfasına git
                driver.Navigate().GoToUrl(BASE_URL);
                await Task.Delay(10000); // Sayfa yüklenme süresini artır
                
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
                
                _logger.LogInformation("Filo Satış sayfası yüklendi. Tarih filtreleri ayarlanıyor...");
                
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
                    
                    // Resimden görülen gerçek alanlar - Bitiş tarihi (30.06.2025 formatında)
                    ("name", "ctl00$CPH$dtpTarih$dtpTarih$Date2"),
                    ("id", "ctl00_CPH_dtpTarih_dtpTarih_Date2"),
                    ("css", "input[name='ctl00$CPH$dtpTarih$dtpTarih$Date2']"),
                    ("xpath", "//input[@name='ctl00$CPH$dtpTarih$dtpTarih$Date2']"),
                    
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
                
                // Başlangıç tarihi alanını bul - sadece Date1 içeren selector'ları kullan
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
                
                // Bitiş tarihi alanını bul - sadece Date2 içeren selector'ları kullan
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
                
                if (startDateField != null && endDateField != null)
                {
                    _logger.LogInformation("Tarih alanları bulundu. Değerler giriliyor...");
                    
                    // Tarih formatını ayarla (resimden görülen format: 1.06.2025)
                    var startDateStr = startDate.ToString("d.MM.yyyy");
                    var endDateStr = endDate.ToString("d.MM.yyyy");
                    
                    _logger.LogInformation($"Girilecek tarih değerleri: {startDateStr} - {endDateStr}");
                    
                    // Önce mevcut değerleri temizle ve yeni değerleri gir
                    try
                    {
                        // Manuel giriş ile başla
                        startDateField.Clear();
                        await Task.Delay(500);
                        startDateField.SendKeys(startDateStr);
                        await Task.Delay(500);
                        startDateField.SendKeys(Keys.Tab);
                        await Task.Delay(500);
                        
                        endDateField.Clear();
                        await Task.Delay(500);
                        endDateField.SendKeys(endDateStr);
                        await Task.Delay(500);
                        endDateField.SendKeys(Keys.Tab);
                        await Task.Delay(1000);
                        
                        _logger.LogInformation("Manuel tarih girişi tamamlandı");
                        
                        // Tarih değerlerinin doğru girildiğini kontrol et
                        var actualStartValue = startDateField.GetAttribute("value");
                        var actualEndValue = endDateField.GetAttribute("value");
                        _logger.LogInformation($"Girilen tarih değerleri kontrol edildi: {actualStartValue} - {actualEndValue}");
                        
                        // JavaScript ile event'leri tetikle
                        var dateScript = $@"
                            // Tarih değişikliklerini tetikle
                            arguments[0].dispatchEvent(new Event('change', {{ bubbles: true }}));
                            arguments[1].dispatchEvent(new Event('change', {{ bubbles: true }}));
                            arguments[0].dispatchEvent(new Event('blur', {{ bubbles: true }}));
                            arguments[1].dispatchEvent(new Event('blur', {{ bubbles: true }}));
                            arguments[0].dispatchEvent(new Event('input', {{ bubbles: true }}));
                            arguments[1].dispatchEvent(new Event('input', {{ bubbles: true }}));
                        ";
                        
                        ((IJavaScriptExecutor)driver).ExecuteScript(dateScript, startDateField, endDateField);
                        _logger.LogInformation("JavaScript ile tarih event'leri tetiklendi");
                        
                        await Task.Delay(2000); // Event'lerin işlenmesini bekle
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
                            ";
                            
                            ((IJavaScriptExecutor)driver).ExecuteScript(dateScript, startDateField, endDateField);
                            _logger.LogInformation($"JavaScript ile tarih değerleri girildi ve event'ler tetiklendi: {startDateStr} - {endDateStr}");
                            
                            await Task.Delay(2000); // Event'lerin işlenmesini bekle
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
                            var startField = document.querySelector('input[name*=""Date1""]') || 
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
                            var endField = document.querySelector('input[name*=""Date2""]') || 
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
                    
                await Task.Delay(3000); // Tarih değişikliklerinin işlenmesini bekle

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
                    var startTimeField = driver.FindElements(By.Name("ctl00$CPH$dtpTarih$dtpTarih$Date1Time1")).FirstOrDefault();
                    var endTimeField = driver.FindElements(By.Name("ctl00$CPH$dtpTarih$dtpTarih$Date2Time1")).FirstOrDefault();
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
                
                // Hedef: 'e' ikonunun iki SAĞINDAKI Excel ikonuna tıklayıp, ardından Raporla'ya basmak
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
                        // Eşleşme başarılıysa doğrudan Raporla'ya geçelim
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
                            By.XPath("//input[@type='submit' and contains(@value, 'Rapor')]")
                        };

                        foreach (var selector in reportButtonSelectors)
                        {
                            try
                            {
                                reportButton = driver.FindElement(selector);
                                _logger.LogInformation($"Raporla butonu bulundu (özel hedef): {selector}");
                                break;
                            }
                            catch { }
                        }

                        if (reportButton != null)
                        {
                            try
                            {
                                ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", reportButton);
                                _logger.LogInformation("Raporla butonu tıklandı (özel hedef)");
                            }
                            catch (Exception jsEx)
                            {
                                _logger.LogWarning($"Raporla JS tıklama başarısız (özel hedef): {jsEx.Message}. Normal tıklama deneniyor...");
                                reportButton.Click();
                                _logger.LogInformation("Raporla butonu tıklandı (normal)");
                            }
                            await Task.Delay(15000);
                            _logger.LogInformation("Özel hedef akışı tamamlandı. İndirme bekleniyor...");
                        }
                        else
                        {
                            _logger.LogWarning("Raporla butonu bulunamadı (özel hedef). Genel aramaya devam edilecek.");
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning($"Özel hedef akışında hata: {ex.Message}");
                }

                // Eğer img veya a elementlerinde Excel butonu bulunduysa, tıkla ve ardından Raporla'yı tıkla
                if (excelButton != null)
                {
                    try
                    {
                        _logger.LogInformation("Excel butonu bulundu. Önce Excel, sonra Raporla tıklanacak.");

                        // Excel'i tıkla (önce JS, sonra normal)
                        try
                        {
                            ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", excelButton);
                            _logger.LogInformation("JavaScript ile Excel butonu tıklandı");
                        }
                        catch (Exception jsClickEx)
                        {
                            _logger.LogWarning($"Excel butonunda JS tıklama başarısız: {jsClickEx.Message}. Normal tıklama deneniyor...");
                            excelButton.Click();
                            _logger.LogInformation("Normal Excel tıklaması yapıldı");
                        }

                        await Task.Delay(3000);

                        // Ardından Raporla butonunu bul ve tıkla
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
                                ((IJavaScriptExecutor)driver).ExecuteScript("arguments[0].click();", reportButton);
                                _logger.LogInformation("JavaScript ile Raporla butonu tıklandı");
                            }
                            catch (Exception jsEx)
                            {
                                _logger.LogWarning($"Raporla JS tıklama başarısız: {jsEx.Message}. Normal tıklama deneniyor...");
                                reportButton.Click();
                                _logger.LogInformation("Normal Raporla tıklaması yapıldı");
                            }

                            await Task.Delay(15000);
                            _logger.LogInformation("Excel ve Raporla sıralı tıklama tamamlandı. İndirmenin bitmesi bekleniyor...");
                        }
                        else
                        {
                            _logger.LogWarning("Raporla butonu bulunamadı. JS fallback aşamasına geçilecek.");
                        }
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
                var downloadedFiles = Directory.GetFiles(userDownloadPath, "*.xlsx").OrderByDescending(f => File.GetLastWriteTime(f)).ToList();
                
                if (downloadedFiles.Any())
                {
                    var latestFile = downloadedFiles.First();
                    _logger.LogInformation($"İndirilen dosya bulundu: {latestFile}");
                    
                    // Dosyayı proje klasörüne kopyala
                    var fileName = $"filo_satis_{startDate:yyyyMMdd}_{endDate:yyyyMMdd}.xlsx";
                    var targetPath = Path.Combine("Data", "ScrapedFiles", fileName);
                    
                    // Klasör yoksa oluştur
                    Directory.CreateDirectory(Path.GetDirectoryName(targetPath));
                    
                    File.Copy(latestFile, targetPath, true);
                    _logger.LogInformation($"Dosya kopyalandı: {targetPath}");
                    
                    return (true, "Veri başarıyla çekildi", fileName);
                }
                else
                {
                    _logger.LogWarning("İndirilen dosya bulunamadı!");
                    return (false, "İndirilen dosya bulunamadı", "");
                }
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