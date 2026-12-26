using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The merchant's stall near the shrine. A player standing within Reach can open it and buy, at any time in a run. It is
    // scenery to everyone: it blocks the way, and having no Health it can't be attacked.
    public class SiegeShop : MonoBehaviour
    {
        public const float Reach = 4f;

        // How much further away the server still accepts a purchase: a player it hasn't heard the last steps of may already
        // stand inside the ring on their own screen.
        const float Grace = 1f;

        // The part nobody can walk through. One plain box round the whole stall, so there is no nook to be caught in.
        static readonly Vector3 SolidCentre = new Vector3(0f, 1.5f, -0.2f), SolidSize = new Vector3(4.4f, 3f, 2.9f);

        // Run on every machine. Faces the shrine.
        public static SiegeShop Build(Vector3 at)
        {
            var go = new GameObject("Siege Shop");
            Vector3 front = SiegeMap.Shrine - at;
            front.y = 0f;
            go.transform.SetPositionAndRotation(at, front.sqrMagnitude > 0.01f ? Quaternion.LookRotation(front) : Quaternion.identity);
            var solid = go.AddComponent<BoxCollider>();
            solid.center = SolidCentre;
            solid.size = SolidSize;
            var shop = go.AddComponent<SiegeShop>();
            if (!NetGame.IsDedicated) go.AddComponent<SiegeStall>().Build(shop);
            return shop;
        }

        public bool InReach(Vector3 position) => Within(position, Reach);

        bool Within(Vector3 position, float distance)
        {
            Vector3 off = position - transform.position;
            off.y = 0f;
            return off.magnitude <= distance;
        }

        // Why this hero can't buy this item right now, or None. The panel asks the same question the server does, so what it
        // offers is what the server accepts.
        public SiegeRefusal Check(SiegeHero hero, int item, out SiegeDeal deal) => Check(hero, item, Reach, out deal);

        SiegeRefusal Check(SiegeHero hero, int item, float reach, out SiegeDeal deal)
        {
            deal = default;
            if (hero == null || !hero.TryGetComponent(out Health health) || health.IsDead) return SiegeRefusal.Dead;
            deal = hero.Items.DealFor(SiegeItemCatalog.Get(item));
            if (deal.Refusal != SiegeRefusal.None) return deal.Refusal;
            if (!Within(hero.transform.position, reach)) return SiegeRefusal.TooFar;
            return deal.Cost > hero.Gold ? SiegeRefusal.TooPoor : SiegeRefusal.None;
        }

        // Is there anything this hero could buy that is a step up from what they wear? Asked from anywhere.
        public static bool Worthwhile(SiegeHero hero)
        {
            foreach (SiegeItem item in SiegeItemCatalog.All)
            {
                SiegeDeal deal = hero.Items.DealFor(item);
                if (deal.Refusal == SiegeRefusal.None && deal.Cost <= hero.Gold && (deal.Replaces == null || deal.Upgrade || item.Price > deal.Replaces.Price)) return true;
            }
            return false;
        }

        // Server: `hero` asks for an item, or to sell what is in a place of their inventory. Refuses anything that isn't allowed.
        public void ServerBuy(SiegeHero hero, int item)
        {
            if (Check(hero, item, Reach + Grace, out SiegeDeal deal) != SiegeRefusal.None) return;
            if (deal.Cost >= 0) hero.TrySpend(deal.Cost);
            else hero.Award(-deal.Cost, 0);
            hero.Items.Put(deal.Place, item);
            hero.Changed();
        }

        public void ServerSell(SiegeHero hero, int place)
        {
            if (hero == null || place < 0 || place >= SiegeInventory.Places.Length) return;
            SiegeItem item = hero.Items.At(place);
            if (item == null || !hero.TryGetComponent(out Health health) || health.IsDead || !Within(hero.transform.position, Reach + Grace)) return;
            hero.Items.Put(place, SiegeItemCatalog.None);
            hero.Award(item.SellValue, 0);
            hero.Changed();
        }
    }
}
