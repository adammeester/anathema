using Anathema.Combat;
using Anathema.Net;
using UnityEngine;

namespace Anathema.Siege
{
    // The merchant's counter, in a room of its own off the plaza. A player standing within Reach of the spot in front of it can
    // open it and buy, at any time in a run. It is scenery to everyone: the floor ends at the counter (SiegeMap.ShopRoom), and
    // having no Health it can't be attacked.
    public class SiegeShop : MonoBehaviour
    {
        public const float Reach = 4f;

        // How much further away the server still accepts a purchase: a player it hasn't heard the last steps of may already
        // stand inside the ring on their own screen.
        const float Grace = 1f;

        // Where the screen shows the key and the merchant's name: over the roof, clear of the merchant.
        public Vector3 Sign => transform.position + new Vector3(0f, 5.4f, SiegeMap.ShopBack);

        // The top of the merchant's hood, behind the counter.
        public Vector3 Merchant => transform.position + new Vector3(0f, 2.4f, SiegeMap.ShopRoom.yMax - SiegeMap.Shop.z + 1.85f);

        // Run on every machine. `at` is where customers stand; the counter is behind it and faces them.
        public static SiegeShop Build(Vector3 at)
        {
            var go = new GameObject("Siege Shop");
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(SiegeMap.ShopFacing));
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
            if (Locked(SiegeItemCatalog.Get(item))) return SiegeRefusal.Locked;
            if (!Within(hero.transform.position, reach)) return SiegeRefusal.TooFar;
            return deal.Cost > hero.Gold ? SiegeRefusal.TooPoor : SiegeRefusal.None;
        }

        // Does the merchant still wait for a boss to fall before making this?
        public static bool Locked(SiegeItem item) => item.Bosses > (SiegeGame.Current != null ? SiegeGame.Current.BossesDown : 0);

        // Is there anything this hero could buy that is a step up from what they wear? Asked from anywhere.
        public static bool Worthwhile(SiegeHero hero)
        {
            foreach (SiegeItem item in SiegeItemCatalog.All)
            {
                if (Locked(item)) continue;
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
            else hero.Refund(-deal.Cost);
            for (int place = 0; place < SiegeInventory.Places.Length; place++)
                if (deal.Uses(place)) hero.Items.Put(place, SiegeItemCatalog.None);
            hero.Items.Put(deal.Place, item);
            hero.Changed();
        }

        public void ServerSell(SiegeHero hero, int place)
        {
            if (hero == null || place < 0 || place >= SiegeInventory.Places.Length) return;
            SiegeItem item = hero.Items.At(place);
            // An artefact can't be won twice, so it can't be given away for nothing either.
            if (item == null || item.Artefact || !hero.TryGetComponent(out Health health) || health.IsDead || !Within(hero.transform.position, Reach + Grace)) return;
            hero.Items.Put(place, SiegeItemCatalog.None);
            hero.Refund(item.SellValue);
            hero.Changed();
        }
    }
}
