using System.Linq;
using DooDesch.Localization;
using Reflash.Wire;
using Il2CppScheduleOne.Delivery;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Money;
using Il2CppScheduleOne.UI.Phone.Delivery;

namespace Reflash.Game
{
    /// <summary>
    /// Deliveries, driven through the vanilla screen rather than around it.
    ///
    /// This is the one adapter that talks to the hidden vanilla UI on purpose. <c>DeliveryShop.SubmitOrder</c> is a
    /// single transaction over five subsystems - the fee from DeliveryConfiguration, a VariableDatabase
    /// notification per line, the DeliveryInstance and its id, the server call, the receipt, and the money - and
    /// every one of those is a rule that can change in a balance patch. Reimplementing it would work today and
    /// diverge silently later, so instead the quantities are filled into the game's own listing entries and its own
    /// submit is pressed.
    ///
    /// The vanilla panel stays inactive throughout; nothing here activates it. Its objects exist because the mod
    /// suppresses SetOpen rather than destroying anything, which is exactly what makes this possible.
    /// </summary>
    internal sealed class DeliveryGame : IDeliverySource, INeedsAppHandle
    {
        /// <summary>The shopkeepers' pictures, published as s1://shop-&lt;id&gt; a few per tick.</summary>
        private readonly SpriteFeed _icons = new SpriteFeed("shop-");

        public void UseHandle(Sideload.Api.AppHandle handle) => _icons.UseHandle(handle);

        /// <summary>Runs every tick from the pulse - the pictures are one readback each and go out gradually.</summary>
        public void WarmIcons() => _icons.Warm(Faces());

        private static IEnumerable<KeyValuePair<string, UnityEngine.Sprite>> Faces()
        {
            foreach (DeliveryApp.DeliveryShopElement element in Cards())
            {
                UnityEngine.UI.Image picture = Portrait(element);
                if (picture != null && picture.sprite != null)
                    yield return new KeyValuePair<string, UnityEngine.Sprite>(IconKey(element.Shop), picture.sprite);

                // The goods too, under their item id. One feed for both because a shop's picture and a jar's are
                // the same kind of thing to publish, and the ids cannot collide.
                var entries = element.Shop.listingEntries;
                if (entries == null) continue;

                for (int i = 0; i < entries.Count; i++)
                {
                    ListingEntry entry = entries[i];
                    if (entry?.MatchingListing?.Item == null) continue;

                    yield return new KeyValuePair<string, UnityEngine.Sprite>(
                        entry.MatchingListing.Item.ID, entry.MatchingListing.Item.Icon);
                }
            }
        }

        /// <summary>Whether the player's rank is high enough to buy this at all - vanilla's own gate.</summary>
        private static bool Unlocked(Il2CppScheduleOne.ItemFramework.ItemDefinition item)
        {
            try
            {
                var storable = item.TryCast<Il2CppScheduleOne.ItemFramework.StorableItemDefinition>();
                return storable == null || storable.IsUnlocked;
            }
            catch
            {
                return true;
            }
        }

        public int Balance =>
            NetworkSingleton<MoneyManager>.InstanceExists
                ? (int)Math.Round(GameVersion.OnlineBalance(NetworkSingleton<MoneyManager>.Instance))
                : 0;

        public List<ShopView> Shops()
        {
            var views = new List<ShopView>();

            foreach (DeliveryApp.DeliveryShopElement element in Cards())
            {
                DeliveryShop shop = element.Shop;

                var view = new ShopView
                {
                    Id = ShopId(shop),
                    Name = Label(element, 0, shop.MatchingShop?.ShopName ?? GameVersion.ShopKey(shop)),
                    Description = Label(element, 1, ""),
                    Colour = GameVersion.TryShopColour(shop, out var shopColour) ? Hex(shopColour) : "",
                    IconKey = IconKey(shop),
                    HasIcon = _icons.Has(IconKey(shop)),
                };

                Summarise(shop, view);

                var entries = shop.listingEntries;
                if (entries != null)
                {
                    for (int i = 0; i < entries.Count; i++)
                    {
                        ListingEntry entry = entries[i];
                        if (entry?.MatchingListing?.Item == null) continue;

                        int price = (int)Math.Round(entry.MatchingListing.Price);
                        var item = entry.MatchingListing.Item;

                        view.Listings.Add(new ListingView
                        {
                            Id = item.ID,
                            Name = Text.Clean(item.Name),
                            Price = price,
                            Quantity = entry.SelectedQuantity,
                            Affordable = price <= Balance,
                            HasIcon = _icons.Has(item.ID),
                            Locked = !Unlocked(item),
                        });
                    }
                }

                views.Add(view);
            }

            return views;
        }

        public List<DeliveryView> Active()
        {
            var views = new List<DeliveryView>();
            if (!NetworkSingleton<DeliveryManager>.InstanceExists) return views;

            var deliveries = NetworkSingleton<DeliveryManager>.Instance.Deliveries;
            if (deliveries == null) return views;

            DeliveryStatusDisplay look = PlayerSingleton<DeliveryApp>.Instance?._deliveryStatusDisplayPrefab;
            if (look == null) Core.Log.Warning("[Reflash/delivery] no status display prefab - active orders drawn without colours");

            var order = new List<KeyValuePair<int, DeliveryView>>();

            for (int i = 0; i < deliveries.Count; i++)
            {
                DeliveryInstance d = deliveries[i];
                if (d == null) continue;

                string shopKey = GameVersion.ShopKeyOf(d);
                DeliveryShop shop = ShopNamed(shopKey);

                var view = new DeliveryView
                {
                    Id = d.DeliveryID,
                    Shop = ShopDisplayName(shop, shopKey),
                    Destination = d.Destination != null ? Text.Clean(d.Destination.PropertyName) : PropertyNamed(d.DestinationCode),
                    Dock = L10n.T("Loading Dock {0}", d.LoadingDockIndex + 1),
                    ShopId = shop == null ? "" : ShopId(shop),
                    ShopColour = ColourOf(look?._shopTextColorFont, shopKey),
                    Description = DescriptionOf(shop),
                };

                // Vanilla's DeliveryStatusDisplay.RefreshStatus, word for word.
                if (d.Status == EDeliveryStatus.InTransit)
                {
                    view.Status = L10n.T("{0}h {1}m", d.TimeUntilArrival / 60, d.TimeUntilArrival % 60);
                    if (look != null) view.StatusColour = Hex(look.StatusColor_Transit);
                }
                else if (d.Status == EDeliveryStatus.Waiting)
                {
                    view.Status = L10n.T("Waiting");
                    if (look != null) view.StatusColour = Hex(look.StatusColor_Waiting);
                }
                else if (d.Status == EDeliveryStatus.Arrived)
                {
                    view.Status = L10n.T("Arrived");
                    if (look != null) view.StatusColour = Hex(look.StatusColor_Arrived);
                }

                AddItems(view, d.Items);
                order.Add(new KeyValuePair<int, DeliveryView>(d.GetTimeStatus(), view));
            }

            // Arrived first, then waiting, then the soonest - vanilla's SortStatusDisplays. OrderBy is stable, so two
            // orders due at the same minute keep the order they were placed in.
            foreach (var pair in order.OrderBy(p => p.Key)) views.Add(pair.Value);
            return views;
        }

        public List<DeliveryView> History()
        {
            var views = new List<DeliveryView>();
            if (!NetworkSingleton<DeliveryManager>.InstanceExists) return views;

            DeliveryManager mgr = NetworkSingleton<DeliveryManager>.Instance;
            var receipts = mgr.DisplayedDeliveryHistory;
            if (receipts == null) return views;

            var looks = PlayerSingleton<DeliveryApp>.Instance?._pastDeliveries;
            DeliveryReceiptDisplay look = looks != null && looks.Length > 0 ? looks[0] : null;
            if (look == null) Core.Log.Warning("[Reflash/delivery] no receipt display - past orders drawn without colours");

            int balance = Balance;

            // Newest first: vanilla reverses the list before it fills its cards.
            for (int i = receipts.Count - 1; i >= 0; i--)
            {
                DeliveryReceipt r = receipts[i];

                // Vanilla's IsValidReceipt: an order still on its way belongs to the other tab.
                if (r == null || string.IsNullOrEmpty(r.DeliveryID) || IsActive(mgr, r.DeliveryID)) continue;

                string shopKey = GameVersion.ShopKeyOf(r);
                DeliveryShop shop = ShopNamed(shopKey);

                var view = new DeliveryView
                {
                    Id = r.DeliveryID,
                    Shop = ShopDisplayName(shop, shopKey),
                    Destination = PropertyNamed(r.DestinationCode),
                    Dock = L10n.T("Loading Dock {0}", r.LoadingDockIndex + 1),
                    Status = L10n.T("Delivered"),
                    ShopId = shop == null ? "" : ShopId(shop),
                    ShopColour = ColourOf(look?._shopTextColorFont, shopKey),
                    Description = DescriptionOf(shop),
                };

                // The price on the button is vanilla's GetDeliveryCost - the goods at today's prices plus the delivery
                // fee - and the button is enabled by vanilla's own CanReorder.
                if (shop != null)
                {
                    try
                    {
                        float cost = shop.GetDeliveryCost(r);
                        view.Total = (int)Math.Round(cost);
                        view.Affordable = cost <= balance;
                        view.PriceColour = ColourOf(look?._generalColorFont, view.Affordable ? "Cash" : "Debt");
                        view.CanReorder = shop.CanReorder(r, out string reason);
                        view.Reason = view.CanReorder ? "" : Text.Clean(reason);
                    }
                    catch (Exception e)
                    {
                        Core.Log.Warning($"[Reflash/delivery] could not price receipt {r.DeliveryID}: {e.Message}");
                    }
                }

                AddItems(view, r.Items);
                views.Add(view);
            }

            return views;
        }

        private static bool IsActive(DeliveryManager mgr, string id)
        {
            var deliveries = mgr.Deliveries;
            if (deliveries == null) return false;

            for (int i = 0; i < deliveries.Count; i++)
                if (deliveries[i] != null && deliveries[i].DeliveryID == id) return true;

            return false;
        }

        /// <summary>A named colour from one of vanilla's ColorFont tables, or "" where there is no table.</summary>
        private static string ColourOf(ColorFont font, string name)
        {
            if (font == null) return "";

            try { return Hex(font.GetColour(name)); }
            catch (Exception e)
            {
                Core.Log.Warning($"[Reflash/delivery] no colour for '{name}': {e.Message}");
                return "";
            }
        }

        /// <summary>
        /// The shop name on an order. 0.4.7 keeps the store's display name on the order itself; 0.4.8 keeps only a
        /// shop code, so the name is the matching shop's own (localized) one.
        /// </summary>
        private static string ShopDisplayName(DeliveryShop shop, string shopKey)
        {
            string localized = shop?.MatchingShop?.ShopName;
            return Text.Clean(string.IsNullOrEmpty(localized) ? shopKey : localized);
        }

        /// <summary>The line vanilla prints under the shop name - the shop interface's own description.</summary>
        private static string DescriptionOf(DeliveryShop shop)
        {
            if (shop?.MatchingShop == null) return "";
            return Text.Clean(shop.MatchingShop.ShopDescription);
        }

        /// <summary>
        /// A destination code as the player reads it - "storageunit" becomes "Storage Unit". Vanilla asks the
        /// PropertyManager for exactly this and shows PropertyName; the raw code is an internal id and looks like
        /// one on the card.
        /// </summary>
        private static string PropertyNamed(string code)
        {
            string raw = Text.Clean(code);
            if (raw.Length == 0) return "";

            try
            {
                if (Singleton<Il2CppScheduleOne.Property.PropertyManager>.InstanceExists)
                {
                    var property = Singleton<Il2CppScheduleOne.Property.PropertyManager>.Instance.GetProperty(raw);
                    if (property != null)
                    {
                        string name = Text.Clean(property.PropertyName);
                        if (name.Length > 0) return name;
                    }
                }
            }
            catch (Exception e)
            {
                Core.Log.Warning($"[Reflash/delivery] no property for '{raw}', showing the code: {e.Message}");
            }

            return raw;
        }

        /// <summary>Vanilla's receipt and status cards hold eight item rows; the last one turns into "+N more...".</summary>
        private const int MaxItemsShown = 8;

        /// <summary>
        /// The lines of an order: quantity, name and picture, the way vanilla's ItemEntryUI shows them. An order keeps
        /// only item ids; the registry knows the name, and the picture is the one the shops tab already published
        /// under the same id.
        /// </summary>
        private void AddItems(DeliveryView view,
                              Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<Il2CppScheduleOne.DevUtilities.StringIntPair> items)
        {
            if (items == null) return;

            int count = items.Length;
            for (int i = 0; i < count && i < MaxItemsShown; i++)
            {
                if (i == MaxItemsShown - 1 && count > MaxItemsShown)
                {
                    view.Items.Add(new DeliveryItemView { Name = L10n.T("+{0} more...", count - i) });
                    break;
                }

                var pair = items[i];
                if (pair == null) continue;

                string name = Text.Clean(pair.String);
                try
                {
                    var item = Il2CppScheduleOne.Registry.GetItem(pair.String);
                    if (item != null) name = Text.Clean(item.Name);
                }
                catch (Exception e)
                {
                    Core.Log.Warning($"[Reflash/delivery] no registry item '{pair.String}', showing the id: {e.Message}");
                }

                view.Items.Add(new DeliveryItemView
                {
                    Id = pair.String ?? "",
                    Name = name,
                    Quantity = pair.Int,
                    HasIcon = _icons.Has(pair.String),
                });
            }
        }

        public string Order(string shopId, IReadOnlyList<KeyValuePair<string, int>> quantities)
        {
            DeliveryShop shop = FindShop(shopId);
            if (shop == null) return Reply.NotFound;

            var entries = shop.listingEntries;
            if (entries == null) return Reply.NotFound;

            // Clear first. A previous order - or a quantity the vanilla screen was left holding - would otherwise
            // ride along with this one.
            for (int i = 0; i < entries.Count; i++) entries[i]?.SetQuantity(0, false);

            int filled = 0;
            for (int q = 0; q < quantities.Count; q++)
            {
                ListingEntry entry = FindEntry(entries, quantities[q].Key);
                if (entry == null) continue;

                entry.SetQuantity(quantities[q].Value, false);
                filled++;
            }

            if (filled == 0) return Reply.NotFound;

            // The game's own gate, so a refusal reads the same as it would on the vanilla screen - no money, no
            // dock, nothing selected.
            if (!shop.CanOrder(out string reason))
            {
                for (int i = 0; i < entries.Count; i++) entries[i]?.SetQuantity(0, false);
                Core.Log.Msg($"delivery refused by the game: {reason}");
                return Reply.Refused;
            }

            shop.SubmitOrder("");
            return Reply.Ok;
        }

        /// <summary>
        /// Put quantities into the game's order panel and leave them there.
        ///
        /// Nothing is submitted. The point is the side effect: the panel recalculates its fee, its total and its
        /// delivery time, and those are then read back in <see cref="Summarise"/>. It is the same trick the whole
        /// adapter is built on - drive the screen the game already has rather than reimplement what it knows.
        /// </summary>
        public string Fill(string shopId, IReadOnlyList<KeyValuePair<string, int>> quantities)
        {
            DeliveryShop shop = FindShop(shopId);
            var entries = shop?.listingEntries;
            if (entries == null) return Reply.NotFound;

            // notify: true, unlike the order path. The notification is the whole point here - it is what makes the
            // shop recalculate its fee, its total and its delivery time, and those labels are what gets read back.
            // With it suppressed the panel answered for the basket BEFORE this one.
            for (int i = 0; i < entries.Count; i++) entries[i]?.SetQuantity(0, true);

            if (quantities != null)
                for (int q = 0; q < quantities.Count; q++)
                {
                    ListingEntry entry = FindEntry(entries, quantities[q].Key);
                    entry?.SetQuantity(quantities[q].Value, true);
                }

            return Reply.Ok;
        }

        /// <summary>What the game's order panel says right now, in its own words and its own money format.</summary>
        private static void Summarise(DeliveryShop shop, ShopView view)
        {
            // The dropdowns are filled when the vanilla screen opens the shop, and this mod never opens it - so
            // without this they are empty and there is nowhere to send anything.
            DropdownRef destination = GameVersion.ShopDropdown(shop, dock: false);
            DropdownRef docks = GameVersion.ShopDropdown(shop, dock: true);

            try
            {
                if (destination.Exists && destination.Count == 0)
                    shop.RefreshDestinationUI();

                if (docks.Exists && docks.Count == 0)
                    shop.RefreshLoadingDockUI();
            }
            catch (Exception e)
            {
                Core.Log.Warning($"[Reflash/delivery] could not fill the destination lists of '{GameVersion.ShopKey(shop)}': {e.Message}");
            }

            Options(destination, view.Destinations);
            Options(docks, view.Docks);
            view.DestinationIndex = destination.Value;
            view.DockIndex = docks.Value;

            view.ItemTotal = Read(GameVersion.ShopLabel(shop, "ItemTotalLabel"));
            view.Fee = Read(GameVersion.ShopLabel(shop, "DeliveryFeeLabel"));
            view.OrderTotal = Read(GameVersion.ShopLabel(shop, "OrderTotalLabel"));
            view.Time = Read(GameVersion.ShopLabel(shop, "DeliveryTimeLabel"));

            try
            {
                view.CanOrder = shop.CanOrder(out string reason);
                view.Note = view.CanOrder ? "" : Text.Clean(reason);
            }
            catch
            {
                view.CanOrder = false;
            }
        }

        private static void Options(DropdownRef drop, List<string> into)
        {
            try
            {
                if (!drop.Exists) return;

                for (int i = 0; i < drop.Count; i++)
                    into.Add(Text.Clean(drop.TextAt(i)));
            }
            catch (Exception e)
            {
                Core.Log.Warning($"[Reflash/delivery] a destination list could not be read: {e.Message}");
            }
        }

        /// <summary>
        /// Choose a destination or a loading dock. Written to the game's own dropdown so its onValueChanged runs -
        /// that is what actually books the property and refills the dock list.
        /// </summary>
        public string Choose(string shopId, bool dock, int index)
        {
            DeliveryShop shop = FindShop(shopId);
            if (shop == null) return Reply.NotFound;

            DropdownRef drop = GameVersion.ShopDropdown(shop, dock);
            if (!drop.Exists) return Reply.NotFound;

            if (index < 0 || index >= drop.Count) return Reply.BadArgs;

            drop.Value = index;
            return Reply.Ok;
        }

        private static string Read(string label) => Text.Clean(label);

        public int ActiveCount
        {
            get
            {
                if (!NetworkSingleton<DeliveryManager>.InstanceExists) return 0;

                var deliveries = NetworkSingleton<DeliveryManager>.Instance.Deliveries;
                return deliveries?.Count ?? 0;
            }
        }

        public int Revision
        {
            get
            {
                unchecked
                {
                    int hash = 17;
                    hash = hash * 31 + Balance;

                    if (!NetworkSingleton<DeliveryManager>.InstanceExists) return hash;

                    DeliveryManager mgr = NetworkSingleton<DeliveryManager>.Instance;
                    var deliveries = mgr.Deliveries;
                    hash = hash * 31 + (deliveries?.Count ?? 0);

                    if (deliveries != null)
                    {
                        for (int i = 0; i < deliveries.Count; i++)
                        {
                            DeliveryInstance d = deliveries[i];
                            if (d == null) continue;

                            hash = hash * 31 + (int)d.Status;
                            hash = hash * 31 + d.TimeUntilArrival;
                        }
                    }

                    var history = mgr.DisplayedDeliveryHistory;
                    hash = hash * 31 + (history?.Count ?? 0);
                    return hash;
                }
            }
        }

        /// <summary>
        /// The vanilla shop panels. Reached through the hidden DeliveryApp rather than by searching the scene, so
        /// this finds exactly the ones the game itself would order from.
        /// </summary>
        /// <summary>
        /// The cards the vanilla screen would show, and only those.
        ///
        /// Every DeliveryShop in the prefab has a card, but the game switches the button off for the ones that are
        /// not available yet - <c>SetActive(Shop.AvailableByDefault)</c> in DeliveryApp.Start, and more as they are
        /// unlocked. Listing them all instead put nine shops on a screen vanilla shows four on.
        ///
        /// activeSelf rather than activeInHierarchy: the whole app container is switched off by this mod, so
        /// nothing under it is active in the hierarchy and the question would always answer no.
        /// </summary>
        private static List<DeliveryApp.DeliveryShopElement> Cards()
        {
            var cards = new List<DeliveryApp.DeliveryShopElement>();

            var app = PlayerSingleton<DeliveryApp>.Instance;
            var elements = app == null ? null : app._shopElements;
            if (elements == null) return cards;

            for (int i = 0; i < elements.Count; i++)
            {
                DeliveryApp.DeliveryShopElement element = elements[i];
                if (element?.Shop == null || element.Button == null) continue;
                if (element.Shop.MatchingShop == null) continue;
                if (!element.Button.gameObject.activeSelf) continue;

                cards.Add(element);
            }

            return cards;
        }

        private static List<DeliveryShop> VanillaShops()
        {
            var shops = new List<DeliveryShop>();
            foreach (DeliveryApp.DeliveryShopElement element in Cards()) shops.Add(element.Shop);
            return shops;
        }

        /// <summary>
        /// A line of text off the vanilla card. The name and the description are authored into the button rather
        /// than held in a field, so this is where they actually are - and reading them beats printing the internal
        /// interface name, which is what the player saw before.
        /// </summary>
        private static string Label(DeliveryApp.DeliveryShopElement element, int index, string fallback)
        {
            // Both text components, because this screen mixes them: the game is old enough to have uGUI Text in
            // places and TextMeshPro in others, and asking for only one of them found nothing at all.
            try
            {
                var modern = element.Button.GetComponentsInChildren<Il2CppTMPro.TextMeshProUGUI>(true);
                if (modern != null && index < modern.Length && modern[index] != null)
                {
                    string text = Text.Clean(modern[index].text);
                    if (text.Length > 0) return text;
                }
            }
            catch { }

            try
            {
                var legacy = element.Button.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                if (legacy != null && index < legacy.Length && legacy[index] != null)
                {
                    string text = Text.Clean(legacy[index].text);
                    if (text.Length > 0) return text;
                }
            }
            catch { }

            return Text.Clean(fallback);
        }

        /// <summary>
        /// The shopkeeper's round picture on the card, or null where the card has none.
        ///
        /// The card is <c>&lt;Shop&gt;Button &gt; Icon (a circular mask) &gt; Image</c>, and the portrait is that
        /// Image's sprite - "Dan_Mugshot", "Steve_Mugshot". Nothing assigns it at runtime; it is authored into the
        /// scene, which is why it has to be read off the live object by path rather than asked of the shop.
        ///
        /// The <c>Icon</c> node's own active flag is the whole answer to "which cards have a picture". Both
        /// Gas-Marts carry an Image holding a leftover Steve_Mugshot with the mask switched OFF, and reading the
        /// sprite without checking that flag is exactly how four shops ended up showing two copies of the same
        /// stranger. Vanilla shows a portrait on the two hardware shops and none on the Gas-Marts.
        /// </summary>
        private static UnityEngine.UI.Image Portrait(DeliveryApp.DeliveryShopElement element)
        {
            if (element == null || element.Button == null) return null;

            UnityEngine.Transform icon = element.Button.transform.Find("Icon");
            if (icon == null || !icon.gameObject.activeSelf) return null;

            UnityEngine.Transform image = icon.Find("Image");
            if (image == null) return null;

            var picture = image.GetComponent<UnityEngine.UI.Image>();
            return picture != null && picture.sprite != null ? picture : null;
        }

        private static string Hex(UnityEngine.Color c) => Colours.Hex(c);

        /// <summary>The shop's own name is its id - it is what the game keys deliveries by, and it is stable.</summary>
        private static string ShopId(DeliveryShop shop) => GameVersion.ShopKey(shop);

        /// <summary>
        /// The same shop, as a name a URL can carry.
        ///
        /// The id is the shop's display name - "Dan's Hardware" - which is fine as an identifier and useless as the
        /// tail of a picture's address: the apostrophe and the spaces meant every card asked for a picture the
        /// server could not find, and what showed on all four was the browser's broken-image mark.
        /// </summary>
        private static string IconKey(DeliveryShop shop)
        {
            string id = ShopId(shop);
            var safe = new System.Text.StringBuilder(id.Length);

            foreach (char c in id)
                safe.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : '-');

            return safe.ToString();
        }

        /// <summary>
        /// The shop a receipt names. A receipt keeps the store's NAME, and everything else here is keyed by the
        /// interface name, so the two are matched loosely - the pair agree on ordinary shops and a mismatch only
        /// costs the reorder button, never a wrong order.
        /// </summary>
        private static DeliveryShop ShopNamed(string storeName)
        {
            string wanted = Text.Clean(storeName);
            if (wanted.Length == 0) return null;

            foreach (DeliveryShop shop in VanillaShops())
            {
                string id = ShopId(shop);
                if (string.Equals(id, wanted, StringComparison.OrdinalIgnoreCase)) return shop;
            }

            foreach (DeliveryShop shop in VanillaShops())
            {
                string id = ShopId(shop);
                if (id.Length > 0 && wanted.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0) return shop;
            }

            return null;
        }

        /// <summary>
        /// Place a past order again, exactly as vanilla's Reorder button does: the same shop, the same items and
        /// quantities, through the same gate as any other order.
        /// </summary>
        public string Reorder(string deliveryId)
        {
            if (!NetworkSingleton<DeliveryManager>.InstanceExists) return Reply.NotFound;

            var receipts = NetworkSingleton<DeliveryManager>.Instance.DisplayedDeliveryHistory;
            if (receipts == null) return Reply.NotFound;

            for (int i = 0; i < receipts.Count; i++)
            {
                DeliveryReceipt r = receipts[i];
                if (r == null || r.DeliveryID != deliveryId) continue;

                string shopKey = GameVersion.ShopKeyOf(r);
                DeliveryShop shop = ShopNamed(shopKey);
                if (shop == null || r.Items == null)
                {
                    Core.Log.Warning($"[Reflash/delivery] reorder {deliveryId}: no shop named '{shopKey}'");
                    return Reply.NotFound;
                }

                if (!shop.CanReorder(r, out string reason))
                {
                    Core.Log.Msg($"delivery reorder refused by the game: {reason}");
                    return Reply.Refused;
                }

                // A basket the shops tab left in the panel would ride along with the reorder.
                var entries = shop.listingEntries;
                if (entries != null)
                    for (int k = 0; k < entries.Count; k++) entries[k]?.SetQuantity(0, false);

                // Vanilla's own Reorder: it takes the receipt's destination and dock along with its items, which a
                // plain order through the panel does not - that one was refused with "Select a destination".
                shop.Reorder(r);
                Core.Log.Msg($"delivery reordered: {shopKey} -> {r.DestinationCode}, dock {r.LoadingDockIndex + 1}");
                return Reply.Ok;
            }

            return Reply.NotFound;
        }

        private static DeliveryShop FindShop(string shopId)
        {
            foreach (DeliveryShop shop in VanillaShops())
                if (ShopId(shop) == shopId) return shop;

            return null;
        }

        private static ListingEntry FindEntry(Il2CppSystem.Collections.Generic.List<ListingEntry> entries, string itemId)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                ListingEntry entry = entries[i];
                if (entry?.MatchingListing?.Item != null && entry.MatchingListing.Item.ID == itemId) return entry;
            }

            return null;
        }
    }
}
