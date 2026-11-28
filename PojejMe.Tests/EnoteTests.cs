using Microsoft.VisualStudio.TestTools.UnitTesting;
using PojejMe.Api.Models.Shramba;
using PojejMe.Api.Services;

namespace PojejMe.Tests;

[TestClass]
public class EnoteTests
{
    [TestMethod]
    public void Pretvori_KilogramiVGrame() => Assert.AreEqual(1000m, Enote.Pretvori(1m, Enota.kg, Enota.g));

    [TestMethod]
    public void Pretvori_MililitriVLitre() => Assert.AreEqual(0.5m, Enote.Pretvori(500m, Enota.ml, Enota.l));

    [TestMethod]
    public void Pretvori_GramiVMililitre_GostotaEna() => Assert.AreEqual(250m, Enote.Pretvori(250m, Enota.g, Enota.ml));

    [TestMethod]
    public void Pretvori_IstaEnota_VrneEnako() => Assert.AreEqual(3m, Enote.Pretvori(3m, Enota.kos, Enota.kos));

    [TestMethod]
    public void Pretvori_KosovVGrame_NiMogoce() => Assert.IsNull(Enote.Pretvori(2m, Enota.kos, Enota.g));

    [TestMethod]
    public void Pretvori_GramovVKose_NiMogoce() => Assert.IsNull(Enote.Pretvori(100m, Enota.g, Enota.kos));
}
