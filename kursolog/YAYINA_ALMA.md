# Kursolog – Deneme Amaçlı Yayına Alma Rehberi

Bu rehber, siteyi deneme/test için bir sunucuda yayına almanızı adım adım anlatır.

---

## 1. Yayın Çıktısı (Publish) Alma

### A) Visual Studio ile (Önerilen)

1. **kursolog** projesine sağ tıklayın → **Publish** (Yayımla).
2. **Target** olarak **Folder** (Klasör) seçin → **Next**.
3. **Location** kısmına çıktı klasörünü yazın, örneğin:  
   `C:\Yayin\Kursolog`  
   veya masaüstü:  
   `C:\Users\Arda\Desktop\KursologYayin`
4. **Finish** → **Publish** butonuna tıklayın.
5. Seçtiğiniz klasörde site dosyaları (bin, Content, Scripts, Views, Web.config vb.) oluşur. Bu klasörü sunucuya kopyalayacaksınız.

### B) Komut satırı ile (MSBuild)

Proje klasöründe (kursolog.sln’in olduğu yerde) PowerShell veya CMD açın:

```cmd
msbuild kursolog.sln /p:Configuration=Release /p:DeployOnBuild=true /p:PublishProfile=FolderProfile /p:publishUrl=C:\Yayin\Kursolog
```

Önce bir **Folder** publish profile oluşturmanız gerekebilir (Visual Studio’da bir kez Publish > Folder yapıp kaydedin). Alternatif olarak:

```cmd
cd kursolog
msbuild kursolog.csproj /p:Configuration=Release /t:Build
```

Ardından bin, Content, Scripts, Views, Global.asax, Web.config, favicon.ico dosyalarını manuel olarak bir “yayın” klasörüne kopyalayın (obj ve .cs dosyaları kopyalanmasın).

---

## 2. Sunucu Gereksinimleri

- **Windows Server** (2016/2019/2022) veya **Windows 10/11** (deneme için kendi bilgisayarınız da olabilir).
- **IIS (Internet Information Services)** kurulu olmalı.
- **.NET Framework 4.8** ve **ASP.NET 4.8** yüklü olmalı.

### IIS ve .NET Kurulumu (Sunucuda)

1. **Sunucu Yöneticisi** → **Add roles and features** (Rol ve Özellik Ekle).
2. **Server Roles** adımında:
   - **Web Server (IIS)** işaretleyin.
   - **Application Development** altında **ASP.NET 4.8** (ve gerekirse **.NET Extensibility 4.8**) işaretleyin.
3. Kurulumu tamamlayın.
4. Windows 10/11’de: **Denetim Masası** → **Programlar** → **Windows özelliklerini aç/kapat** → **IIS** ve **.NET Framework 4.8** ile **ASP.NET 4.8** işaretleyin.

---

## 3. IIS’te Site Oluşturma

1. **IIS Manager** açın: `Win + R` → `inetmgr` → Enter.
2. Sol tarafta **Application Pools** (Uygulama Havuzları):
   - **Add Application Pool**: Adı `Kursolog` yapın, **.NET CLR version**: **v4.0**, **Managed pipeline mode**: **Integrated** → OK.
3. Sol tarafta **Sites** (Siteler) üzerine sağ tıklayın → **Add Website**.
   - **Site name**: `Kursolog`
   - **Application pool**: `Kursolog` (yukarıda oluşturduğunuz).
   - **Physical path**: Publish ettiğiniz klasörün yolu (örn. `C:\Yayin\Kursolog`). Bu klasörde Web.config, bin, Content, Views vb. olmalı.
   - **Binding**:  
     - Deneme için **http**, **Port 80** (veya isterseniz 8080).  
     - Bilgisayarın IP’si veya **localhost** ile test edebilirsiniz.  
     - İsterseniz **Host name** (örn. `kursolog.test.com`) ekleyebilirsiniz.
4. **OK** ile siteyi oluşturun.
5. Uygulama havuzuna sağ tıklayıp **Advanced Settings** → **Identity** kısmında gerekirse uygun bir hesap seçin (varsayılan ApplicationPoolIdentity genelde yeterlidir).

---

## 4. Veritabanı ve Web.config

- Veritabanı zaten **mssql02.trwww.com** üzerinde; **Web.config** içindeki connection string bu sunucuya gidiyor.
- Yayına aldığınız **sunucunun** (veya bilgisayarınızın) bu SQL Server’a **ağ üzerinden erişebilmesi** gerekir (firewall’da 1433 açık, SQL Server uzak bağlantıya izin veriyor olmalı).
- Şifreyi değiştirdiyseniz **Web.config** (yayın klasöründeki) içindeki `KursologDb` connection string’i güncelleyin.
- Deneme bittikten sonra **production** için:
  - **Web.config**’te `<compilation debug="true"` → `debug="false"` yapın.
  - **customErrors** ekleyerek hata mesajlarının dışarı çıkmamasını sağlayın.

---

## 5. Klasör İzinleri

- IIS’in kullandığı uygulama havuzu hesabı (genelde **IIS AppPool\Kursolog**), site klasörüne **Read** ve **Execute** yetkisine sahip olmalı.
- Klasöre sağ tık → **Properties** → **Security** → **Edit** → **Add** → `IIS AppPool\Kursolog` yazın → **Read & Execute** verin.

---

## 6. Test

1. Tarayıcıda: `http://localhost` veya `http://sunucu-ip` (port 80 kullandıysanız).
2. Ana sayfa, giriş, kayıt, kurum başvurusu, personel girişi sayfalarını deneyin.
3. Veritabanı bağlantısı hata verirse: sunucudan **mssql02.trwww.com**’a telnet/ping ve SQL bağlantısını kontrol edin.

---

## 7. Hızlı Özet (Kendi Bilgisayarınızda Deneme)

1. Visual Studio’da projeyi **Folder**’a **Publish** edin.
2. Windows’ta **IIS** ve **ASP.NET 4.8** kurulu olsun.
3. IIS’te **Kursolog** adında bir **site** oluşturun; fiziksel yol = publish klasörü.
4. Tarayıcıda `http://localhost` ile siteyi açın.

---

## Sorun Giderme

| Sorun | Olası çözüm |
|-------|-------------|
| 403 / 500 hatası | Klasör izinleri, Application Pool’un .NET 4.0 ve Integrated pipeline olduğunu kontrol edin. |
| Veritabanı bağlantı hatası | Web.config connection string, firewall, SQL Server’ın uzak bağlantıya izin vermesi. |
| Sayfa bulunamadı (404) | IIS’te ASP.NET’in yüklü olduğundan ve doğru app pool’un seçildiğinden emin olun. |
| Görsel/CSS/JS yüklenmiyor | Yayın klasöründe Content, Scripts, img alt klasörleri eksik olabilir; publish’i tekrar alın. |

Bu adımlarla deneme amaçlı yayını alabilirsiniz. Kalıcı yayın için domain, SSL (HTTPS) ve güvenlik ayarlarını ayrıca yapmanız gerekir.
