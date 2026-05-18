using System;
using System.Configuration;
using System.Data.SqlClient;
using System.Web.Mvc;
using kursolog.Attributes;
using kursolog.Helpers;
using kursolog.Hubs;
using kursolog.Models;
using Microsoft.AspNet.SignalR;

namespace kursolog.Controllers
{
    public class AuctionController : Controller
    {
        private static string ConnStr => Environment.GetEnvironmentVariable("KURSOLOG_DB_CONN")
            ?? ConfigurationManager.ConnectionStrings["KursologDb"]?.ConnectionString;

        [HttpGet]
        public ActionResult Detay(string slug, int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var model = AuctionRepository.GetAuctionDetail(conn, id, Session["UserId"] as int?, Session["UserRol"] as int?);
                if (model == null) return HttpNotFound();

                if (!string.Equals(model.Auction.Slug ?? "", slug ?? "", StringComparison.OrdinalIgnoreCase))
                    return RedirectToRoutePermanent("AcikArtirmaDetay", new { slug = model.Auction.Slug, id });

                var social = new KursDetayViewModel { Id = model.Auction.KursId };
                KursDetaySocialLoader.PopulateSocial(
                    social,
                    conn,
                    model.Auction.KursId,
                    Session["UserId"] as int?,
                    Session["UserRol"] as int?,
                    refreshCourseStats: true,
                    kursaKayitliAlreadyResolved: false);
                model.KursSosyal = social;

                return View(model);
            }
        }

        [HttpGet]
        public JsonResult State(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var state = AuctionRepository.GetAuctionState(conn, id, Session["UserId"] as int?);
                if (state == null) return Json(new { ok = false, message = "Açık artırma bulunamadı." }, JsonRequestBehavior.AllowGet);
                return Json(new { ok = true, state }, JsonRequestBehavior.AllowGet);
            }
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult Katil(int id)
        {
            var rol = Session["UserRol"] as int?;
            var userId = Session["UserId"] as int?;
            if (!userId.HasValue || rol != 0) return RedirectToAction("Login", "Account", new { tab = "giris" });

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                try
                {
                    var siparisId = AuctionRepository.CreateOrUpdateDepositOrder(conn, userId.Value, id);
                    TempData["AuctionMesaj"] = "Depozito ödemesi tamamlandi. Açık artırmaya katiliminiz aktif.";
                    return RedirectToAction("OdemeBasarili", "Account", new { id = siparisId });
                }
                catch (Exception ex)
                {
                    TempData["AuctionMesaj"] = ex.Message;
                    var detail = AuctionRepository.GetAuctionDetail(conn, id, userId.Value, 0, requireMarketplaceCheckout: false);
                    if (detail == null) return RedirectToAction("Index", "Home");
                    return RedirectToRoute("AcikArtirmaDetay", new { slug = detail.Auction.Slug, id });
                }
            }
        }

        [AuthorizeSession]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public JsonResult TeklifVer(int id, decimal teklif)
        {
            var rol = Session["UserRol"] as int?;
            var userId = Session["UserId"] as int?;
            if (!userId.HasValue || rol != 0)
                return Json(new { ok = false, message = "Teklif vermek için öğrenci girişi gerekir." });

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                AuctionStateViewModel state;
                string message;
                if (!AuctionRepository.TryPlaceBid(conn, id, userId.Value, teklif, out message, out state))
                    return Json(new { ok = false, message });

                var hub = GlobalHost.ConnectionManager.GetHubContext<AuctionHub>();
                hub.Clients.Group(AuctionHub.GetGroupName(id)).auctionUpdated(state);
                return Json(new { ok = true, message, state });
            }
        }

        [AuthorizeSession]
        [HttpGet]
        public ActionResult Katilimlarim()
        {
            var rol = Session["UserRol"] as int?;
            var userId = Session["UserId"] as int?;
            if (!userId.HasValue || rol != 0) return RedirectToAction("Login", "Account", new { tab = "giris" });

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                return View(AuctionRepository.GetStudentAuctions(conn, userId.Value));
            }
        }

        [AuthorizeSession]
        [HttpGet]
        public ActionResult Kazandiklarim()
        {
            var rol = Session["UserRol"] as int?;
            var userId = Session["UserId"] as int?;
            if (!userId.HasValue || rol != 0) return RedirectToAction("Login", "Account", new { tab = "giris" });

            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var list = AuctionRepository.GetStudentAuctions(conn, userId.Value)
                    .FindAll(x => x.KatilimDurumu == AuctionKatilimDurumlari.Kazandi);
                return View(list);
            }
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumListe()
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                return View(AuctionRepository.GetInstitutionAuctions(conn, (int)Session["KurumId"]));
            }
        }

        [AuthorizeKurum]
        [HttpGet]
        public ActionResult KurumDetay(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var model = AuctionRepository.GetInstitutionAuctionDetail(conn, id, (int)Session["KurumId"]);
                if (model == null) return HttpNotFound();
                return View(model);
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.AcikArtirmalarGoruntule)]
        [HttpGet]
        public ActionResult PersonelListe()
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                ViewBag.ActiveModüleTitle = "Açık Artirmalar";
                return View(AuctionRepository.GetAdminAuctions(conn));
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.AcikArtirmalarGoruntule)]
        [HttpGet]
        public ActionResult PersonelDetay(int id)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                var model = AuctionRepository.GetAdminAuctionDetail(conn, id);
                if (model == null) return HttpNotFound();
                ViewBag.ActiveModüleTitle = "Açık Artirma Detayi";
                return View(model);
            }
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.AcikArtirmalarYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult IadeIslendi(int id, int kullaniciId, string not)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                TempData["PersonelMesaj"] = AuctionRepository.MarkRefundProcessed(conn, id, kullaniciId, not)
                    ? "Depozito iadesi isaretlendi."
                    : "Iade guncellenemedi.";
            }
            return RedirectToAction("PersonelDetay", new { id });
        }

        [AuthorizePersonel]
        [RequireYetki(YetkiKodlari.AcikArtirmalarYonet)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult KazananKesinlestir(int id, int kullaniciId, bool? mahsupEt, string not)
        {
            using (var conn = new SqlConnection(ConnStr))
            {
                conn.Open();
                TempData["PersonelMesaj"] = AuctionRepository.MarkWinnerSettled(conn, id, kullaniciId, mahsupEt == true, not)
                    ? "Kazanan odeme durumu guncellendi."
                    : "Kazanan kaydi guncellenemedi.";
            }
            return RedirectToAction("PersonelDetay", new { id });
        }
    }
}
