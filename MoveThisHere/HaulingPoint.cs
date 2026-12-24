using KSerialization;
using System;
using UnityEngine;
using STRINGS;
using Newtonsoft.Json.Linq;
using MoveThisHere.Multiplayer;

namespace MoveThisHere
{
    public class HaulingPoint : KMonoBehaviour, ISim1000ms, ISingleSliderControl //, IUserControlledCapacity
    {
#pragma warning disable CS0649
#pragma warning disable IDE0044
        [MyCmpGet]
        private Storage storage;
#pragma warning restore IDE0044
#pragma warning restore CS0649

        [Serialize]
        public bool allowManualPumpingStationFetching;

        [Serialize]
        private float userMaxCapacity = float.PositiveInfinity;

        [Serialize]
        private bool willSelfDestruct = false;

        [Serialize]
        public bool willSpill = false;

        private Tag[] forbidden_tags;

        public float totalMaxCapacity;
        //create new float for total max capacity and now using public capacitykg in Storage to hold user capacity which used to be the max
        //this is a clumsy workaround to use a custom slider to hold user capacity, rather than default iusercontrolledcapacity which is null
        //all because I can't get IUserControlledCapacity to allow decimal values, and I know you nerds are gonna wanna store 35g or something

        public string SliderTitleKey => STRINGS.BUILDINGS.PREFABS.HAULINGPOINT.SLIDER_TITLE;

        public string SliderUnits => GameUtil.GetCurrentMassUnit();
        public float GetSliderMax(int index)
        {
            return totalMaxCapacity;
        }

        public float GetSliderMin(int index)
        {
            return 0.0f;
        }

        public float GetSliderValue(int index)
        {
            return userMaxCapacity;
        }

        public string GetSliderTooltip(int index) => STRINGS.BUILDINGS.PREFABS.HAULINGPOINT.SLIDER_TOOLTIP;

        public string GetSliderTooltipKey(int index)
        {
            return "";
        }
        public void SetSliderValue(float value, int index)
        {
            if (value != userMaxCapacity) //setslidervalue runs each time slider appears AND if changed - check if actually changed to avoid unncessary job interruptions
            {
                ApplySyncedCapacity(value);
            }
        }
        public int SliderDecimalPlaces(int index)
        {
            return 3; //UI limitations make less than 1g a pain to implement
        }


        public float AmountStored => storage.MassStored();


        protected override void OnPrefabInit()
        {
            Initialize(use_logic_meter: false);
        }


        protected FilteredStorageHaulingPoint filteredStorage;

        public string choreTypeID = Db.Get().ChoreTypes.StorageFetch.Id;

        private static readonly EventSystem.IntraObjectHandler<HaulingPoint> OnCopySettingsDelegate = new EventSystem.IntraObjectHandler<HaulingPoint>(delegate (HaulingPoint component, object data)
        {
            component.OnCopySettings(data);
        });
        private static readonly EventSystem.IntraObjectHandler<HaulingPoint> OnRefreshUserMenuDelegate = new EventSystem.IntraObjectHandler<HaulingPoint>(delegate (HaulingPoint component, object data)
        {
            component.OnRefreshUserMenu(data);
        });



        protected void Initialize(bool use_logic_meter)
        {
            //initialize comes first, then spawn
            base.OnPrefabInit();

            ChoreType fetch_chore_type = Db.Get().ChoreTypes.Get(choreTypeID);

            forbidden_tags = ForbiddenTagsFor(allowManualPumpingStationFetching);

            filteredStorage = new FilteredStorageHaulingPoint(this, forbidden_tags, null, use_logic_meter, fetch_chore_type);
            //replacing capacity_control slider in filteredstorage - leave it null and do the logic for it here
            //forbidden tags contains either nothing or pump stations. have to make own copy of filteredstorage just to keep this private field updated

            Subscribe(-905833192, OnCopySettingsDelegate);
            Subscribe(493375141, OnRefreshUserMenuDelegate);

        }

        protected override void OnSpawn()
        {
            base.OnSpawn();

            // One hauling point per cell. An old save may still contain several
            // stacked markers from 2.5.x (or a stale drag could race with a
            // placed one); keep the first live entry and reject the duplicates
            // without deleting objects that already belong to the player.
            if (!HaulingPointNames.AssignOnSpawn(this, BaseName, loadedFromSave))
            {
                Removing = true;
                if (MP.InSession) Debug.Log("[MoveThisHere/MP] rejected duplicate hauling point on cell " + Grid.PosToCell(this));
                return;
            }

            if (userMaxCapacity >= totalMaxCapacity)
            {
                userMaxCapacity = totalMaxCapacity;
            }
            storage.capacityKg = userMaxCapacity; //set this up since capacitykg isn't serialized, I'm sure there is an easier way but whatever
                                                  //must read serialized variables during onspawn, not initialize, I guess they are not unserialized until now.

            RefreshForbiddenTags();
            filteredStorage.FilterChanged();
        }

        private static readonly string BaseName = UI.StripLinkFormatting(STRINGS.BUILDINGS.PREFABS.HAULINGPOINT.NAME);

        // The host can load a save before starting a session. Even an exact
        // copy of the localized building title can be a saved player name.
        private bool loadedFromSave;

        [System.Runtime.Serialization.OnDeserialized]
        private void OnDeserialized()
        {
            loadedFromSave = true;
        }

        // DeleteObject defers destruction until the end of the frame.
        internal bool Removing { get; set; }

        // internal, not private: Dev/DevHarness.cs presses the same user-menu
        // buttons a player clicks, so scripted tests exercise the real handler.
        internal void OnChangeAllowManualPumpingStationFetching()
        {
            allowManualPumpingStationFetching = !allowManualPumpingStationFetching;

            RefreshForbiddenTags();
            filteredStorage.FilterChanged();
            if (MP.InSession && !MP.Applying) pendingState.Capture(this, SettingsFields.AllowBottle);
        }
        internal void OnChangeWillSpill()
        {
            willSpill = !willSpill;
            if (MP.InSession && !MP.Applying) pendingState.Capture(this, SettingsFields.Spill);
        }
        internal void ToggleWillSelfDestruct()
        {
            willSelfDestruct = !willSelfDestruct;
            if (MP.InSession && !MP.Applying) pendingState.Capture(this, SettingsFields.SelfDestruct);
        }

        protected override void OnCleanUp()
        {
            HaulingPointIndex.Current?.Unregister(this);
            filteredStorage.CleanUp();
        }

        // ---- multiplayer sync -------------------------------------------------

        // Non-null: PendingState is a reference type and Update runs before any edit.
        private readonly HaulingPointNet.PendingState pendingState = new HaulingPointNet.PendingState();

        private void Update()
        {
            pendingState.Flush(this);
        }

        /// <summary>Read access for multiplayer and the dev harness.</summary>
        internal bool WillSelfDestruct => willSelfDestruct;

        /// <summary>
        /// Applies the upstream-synced capacity. ONI Together's Slider handler and
        /// the host's single-slider path both call SetSliderValue, so this writes the
        /// whole settings set through ApplySettings (Auto-Bottle stays consistent).
        /// </summary>
        internal void ApplySyncedCapacity(float capacity)
        {
            ApplySettings(capacity, willSelfDestruct, willSpill, allowManualPumpingStationFetching);
        }

        /// <summary>Applies the upstream-synced settings set (copy settings or a state packet).</summary>
        internal bool ApplyNetworkState(float capacity, bool selfDestruct, bool spill, bool allowBottle)
        {
            capacity = ClampCapacity(capacity);
            if (userMaxCapacity == capacity && storage.capacityKg == capacity && willSelfDestruct == selfDestruct
                && willSpill == spill && allowManualPumpingStationFetching == allowBottle) return false;

            ApplySettings(capacity, selfDestruct, spill, allowBottle);
            return true;
        }

        /// <summary>
        /// Keeps capacity from blueprints or the network inside the slider's range;
        /// OnSpawn only clamps values loaded from the save.
        /// </summary>
        private float ClampCapacity(float capacity) =>
            float.IsNaN(capacity) ? userMaxCapacity : Mathf.Clamp(capacity, 0f, totalMaxCapacity);

        /// <summary>
        /// Auto-Bottle off keeps duplicants away from both liquid and gas hand pumps.
        /// Every path derives the fetch filter here so they cannot disagree.
        /// </summary>
        private static Tag[] ForbiddenTagsFor(bool allowBottle) =>
            allowBottle ? new Tag[0] : new Tag[2] { GameTags.LiquidSource, GameTags.GasSource };

        private void RefreshForbiddenTags()
        {
            forbidden_tags = ForbiddenTagsFor(allowManualPumpingStationFetching);
            filteredStorage.SetForbiddenTags(forbidden_tags);
        }

        /// <summary>
        /// The one transition that replaces the whole settings set (network state,
        /// copy settings, blueprints). The Spill and Auto-Drop toggles change a single
        /// field instead, so they do not restart fetch chores.
        /// </summary>
        private void ApplySettings(float capacity, bool selfDestruct, bool spill, bool allowBottle)
        {
            capacity = ClampCapacity(capacity);
            if (capacity > 100f) capacity = (float)Math.Round((decimal)capacity);
            userMaxCapacity = capacity;
            storage.capacityKg = capacity;
            willSelfDestruct = selfDestruct;
            willSpill = spill;
            allowManualPumpingStationFetching = allowBottle;
            RefreshForbiddenTags();
            filteredStorage.FilterChanged();
        }

        // -----------------------------------------------------------------------

        private void OnCopySettings(object data)
        {
            // The copy-settings tool passes the source GameObject; vanilla copy also
            // forwards the same event through CopyBuildingSettings. The source carries
            // the four settings, so a copy applies the whole set and queues the three
            // toggles for the host/other clients (capacity also follows the native
            // slider path when set through ApplySettings).
            GameObject source = ResolveCopySource(data);
            if (source == null) return;
            HaulingPoint component = source.GetComponent<HaulingPoint>();
            if (component == null || component == this) return;

            ApplySettings(component.userMaxCapacity, component.willSelfDestruct,
                component.willSpill, component.allowManualPumpingStationFetching);
            if (MP.InSession && !MP.Applying) pendingState.Capture(this, SettingsFields.All);
        }

        private static GameObject ResolveCopySource(object data)
        {
            if (data is GameObject go) return go;
            if (data is Component component) return component.gameObject;
            return null;
        }

		public static JObject Blueprints_GetData(GameObject source)
		{
			if (source.TryGetComponent<HaulingPoint>(out var behavior))
			{
				return new JObject()
				{
					{ "userMaxCapacity", behavior.userMaxCapacity},
					{ "willSelfDestruct", behavior.willSelfDestruct},
					{ "willSpill", behavior.willSpill},
					{ "allowManualPumpingStationFetching", behavior.allowManualPumpingStationFetching},
				};
			}
			return null;
		}
		public static void Blueprints_SetData(GameObject target, JObject data)
		{
			if (target.TryGetComponent<HaulingPoint>(out var targetHaulingPoint))
			{
				var token_userMaxCapacity = data.GetValue("userMaxCapacity");
				var token_allowManualPumpingStationFetching = data.GetValue("allowManualPumpingStationFetching");
				var token_willSelfDestruct = data.GetValue("willSelfDestruct");
				var token_willSpill = data.GetValue("willSpill");
				if (token_userMaxCapacity == null || token_willSelfDestruct == null || token_willSpill == null || token_allowManualPumpingStationFetching == null)
					return;
                float userMaxCapacity = token_userMaxCapacity.Value<float>();
                bool willSelfDestruct = token_willSelfDestruct.Value<bool>();;
                bool willSpill = token_willSpill.Value<bool>();
                bool allowManualPumpingStationFetching = token_allowManualPumpingStationFetching.Value<bool>();
				
				targetHaulingPoint.ApplySettings(userMaxCapacity, willSelfDestruct, willSpill, allowManualPumpingStationFetching);
				// Deliberately local: Blueprints runs on each peer that applies the blueprint.
				// The marker is unique per cell and NetId, but a blueprint is a local UI action;
				// copy settings (upstream tool sync) is the multiplayer path.
			}
		}

		private void OnRefreshUserMenu(object data)
        {
            //KIconButtonMenu.ButtonInfo button2 = (allowManualPumpingStationFetching ?
            //    new KIconButtonMenu.ButtonInfo("action_bottler_delivery", UI.USERMENUACTIONS.MANUAL_PUMP_DELIVERY.DENIED.NAME, OnChangeAllowManualPumpingStationFetching, Action.NumActions, null, null, null, UI.USERMENUACTIONS.MANUAL_PUMP_DELIVERY.DENIED.TOOLTIP) :
            //    new KIconButtonMenu.ButtonInfo("action_bottler_delivery", UI.USERMENUACTIONS.MANUAL_PUMP_DELIVERY.ALLOWED.NAME, OnChangeAllowManualPumpingStationFetching, Action.NumActions, null, null, null, UI.USERMENUACTIONS.MANUAL_PUMP_DELIVERY.ALLOWED.TOOLTIP));
            KIconButtonMenu.ButtonInfo autoBottleButton = (allowManualPumpingStationFetching ?
                new KIconButtonMenu.ButtonInfo("action_bottler_delivery", STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_BOTTLE_OFF, OnChangeAllowManualPumpingStationFetching, Action.NumActions, null, null, null, STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_BOTTLE_OFF_TOOLTIP) :
                new KIconButtonMenu.ButtonInfo("action_bottler_delivery", STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_BOTTLE_ON, OnChangeAllowManualPumpingStationFetching, Action.NumActions, null, null, null, STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_BOTTLE_ON_TOOLTIP));
            Game.Instance.userMenu.AddButton(base.gameObject, autoBottleButton, 0.4f);

            KIconButtonMenu.ButtonInfo autoDropButton = (willSelfDestruct ?
                new KIconButtonMenu.ButtonInfo("action_empty_contents", STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_DROP_OFF, ToggleWillSelfDestruct, Action.NumActions, null, null, null, STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_DROP_OFF_TOOLTIP) :
                new KIconButtonMenu.ButtonInfo("action_empty_contents", STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_DROP_ON, ToggleWillSelfDestruct, Action.NumActions, null, null, null, STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_DROP_ON_TOOLTIP));
            Game.Instance.userMenu.AddButton(base.gameObject, autoDropButton);

            KIconButtonMenu.ButtonInfo autoSpillButton = (willSpill ?
                new KIconButtonMenu.ButtonInfo("action_bottler_delivery", STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_SPILL_OFF, OnChangeWillSpill, Action.NumActions, null, null, null, STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_SPILL_OFF_TOOLTIP) :
                new KIconButtonMenu.ButtonInfo("action_bottler_delivery", STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_SPILL_ON, OnChangeWillSpill, Action.NumActions, null, null, null, STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.AUTO_SPILL_ON_TOOLTIP));
            Game.Instance.userMenu.AddButton(base.gameObject, autoSpillButton);
        }

        public void Sim1000ms(float dt)
        {
            if (!willSelfDestruct) return;
            if (userMaxCapacity <= 0f) return;
            // In multiplayer the host owns the world state; it performs the removal
            // (and the item drop) once and broadcasts it. Clients must not do it
            // locally or the building would vanish twice / items would duplicate.
            if (MP.Role == SessionRole.Client) return;

            if ((AmountStored / userMaxCapacity) >= .99) //give a little wiggle for sublimination, stock margin doesn't work with low mass
            {
                DeconstructableHaulingPoint deconstructable = GetComponentInParent<DeconstructableHaulingPoint>();
                if (deconstructable != null) deconstructable.OnDeconstruct();
            }
        }

    }
}
