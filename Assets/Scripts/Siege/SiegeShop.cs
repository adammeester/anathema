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

        // Why this hero can't buy this item or recipe right now, or None. The panel asks the same question the server does, so what
        // it offers is what the server accepts.
        public SiegeRefusal Check(SiegeHero hero, int item, out SiegeDeal deal) => Check(hero, item, Reach, out deal);

        SiegeRefusal Check(SiegeHero hero, int item, float reach, out SiegeDeal deal)
        {
            deal = hero != null ? hero.Items.DealFor(SiegeItemCatalog.Get(item)) : new SiegeDeal();
            if (hero == null || !hero.TryGetComponent(out Health health) || health.IsDead) return SiegeRefusal.Dead;
            if (deal.Refusal != SiegeRefusal.None) return deal.Refusal;
            if (Locked(SiegeItemCatalog.Get(item))) return SiegeRefusal.Locked;
            if (!Within(hero.transform.position, reach)) return SiegeRefusal.TooFar;
            return deal.Cost > hero.Gold ? SiegeRefusal.TooPoor : SiegeRefusal.None;
        }

        // Does the merchant still wait for a boss to fall before selling this, or the recipe for it?
        public static bool Locked(SiegeItem item) => item.Bosses > (SiegeGame.Current != null ? SiegeGame.Current.BossesDown : 0);

        // What the merchant would sell this hero next, or null: something meant for their champion's primary attribute, that they
        // can pay for now and that is better than what they wear in its place. Finishing what they have parts of comes
        // before starting on something new. Asked from anywhere.
        public static SiegeItem Advice(SiegeHero hero)
        {
            SiegeItem best = null;
            float most = 0f;
            foreach (SiegeItem item in SiegeItemCatalog.All)
            {
                if (item.Artefact || !item.Suits(hero.Primary) || Locked(item)) continue;
                SiegeDeal deal = hero.Items.DealFor(item);
                if (deal.Refusal != SiegeRefusal.None || deal.Cost > hero.Gold || !StepUp(hero.Items, item, deal)) continue;
                // What has gone into it already counts again.
                float worth = item.Price + (item.Price - deal.Cost);
                if (worth <= most) continue;
                most = worth;
                best = item;
            }
            return best;
        }

        static bool StepUp(SiegeInventory items, SiegeItem item, SiegeDeal deal)
        {
            for (int i = 0; i < SiegeInventory.Bag; i++)
                if (items.At(i) != null && items.At(i).Includes(item)) return false;
            for (int i = 0; i < SiegeInventory.Bag; i++)
                if (SiegeInventory.Places[i] == item.Slot && (items.At(i) == null || deal.Uses(i) || items.At(i).Price < item.Price)) return true;
            return false;
        }

        // Server: `hero` asks for an item, to sell what is in a place of their inventory, or to put it somewhere else. Refuses
        // anything that isn't allowed, whatever the asking machine believes.
        public void ServerBuy(SiegeHero hero, int item)
        {
            if (Check(hero, item, Reach + Grace, out SiegeDeal deal) != SiegeRefusal.None || !hero.TrySpend(deal.Cost)) return;
            hero.Items.Accept(deal);
            hero.Changed();
        }

        // Worn or in the bag, a part or a recipe: all of it is bought back.
        public void ServerSell(SiegeHero hero, int place)
        {
            if (hero == null) return;
            SiegeItem item = hero.Items.At(place);
            // An artefact can't be won twice, so it can't be given away for nothing either.
            if (item == null || item.Artefact || !hero.TryGetComponent(out Health health) || health.IsDead || !Within(hero.transform.position, Reach + Grace)) return;
            hero.Items.Put(place, SiegeItemCatalog.None);
            hero.Refund(item.SellValue);
            hero.Changed();
        }

        // Between the bag and what is worn, anywhere in the arena. It doesn't heal: health comes with what is bought, or taking a
        // plate off and on would be a potion.
        public static void ServerMove(SiegeHero hero, int from, int to)
        {
            if (hero == null || !hero.TryGetComponent(out Health health) || health.IsDead || hero.Items.CanMove(from, to) != SiegeRefusal.None) return;
            hero.Items.Move(from, to);
            hero.Changed(grants: false);
        }
    }
}
