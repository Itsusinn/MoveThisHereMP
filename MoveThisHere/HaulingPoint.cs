using KSerialization;
using System;
using System.Collections.Generic;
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
                if (value > 100f)
                {
                    value = (float)Math.Round((decimal)value);
                    //will round off decimals above 100kg to avoid weird 5g bits when slider is moved instead of typed number
                    //if you really want 200.15kg, use two hauling points
                }
                storage.capacityKg = value;
                userMaxCapacity = value; //set both local and Storage variable, local variable gets kept on save/load
                filteredStorage.FilterChanged();
                NotifyNetworkDirty();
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

            if (userMaxCapacity >= totalMaxCapacity)
            {
                userMaxCapacity = totalMaxCapacity;
            }
            storage.capacityKg = userMaxCapacity; //set this up since capacitykg isn't serialized, I'm sure there is an easier way but whatever
                                                  //must read serialized variables during onspawn, not initialize, I guess they are not unserialized until now.

            RefreshForbiddenTags();
            filteredStorage.FilterChanged();

			AssignUniqueName();
        }
		
		private static readonly string BaseName = UI.StripLinkFormatting(STRINGS.BUILDINGS.PREFABS.HAULINGPOINT.NAME);

		private void AssignUniqueName()
		{
			var userNamed = GetComponent<UserNameable>();
			if (userNamed == null) return;

			string saved = userNamed.savedName;
			bool shouldNumber = string.IsNullOrEmpty(saved) || saved == BaseName;
			if (!shouldNumber) return;

			int maxIndex = 0;
			int cell = Grid.PosToCell(this);

			var all = UnityEngine.Object.FindObjectsOfType<HaulingPoint>();
			foreach (var other in all)
			{
				if (other == null) continue;
				if (other == this) continue;
				if (Grid.PosToCell(other) != cell) continue;

				var otherNamed = other.GetComponent<UserNameable>();
				if (otherNamed == null) continue;

				int idx = ExtractIndex(otherNamed.savedName);
				if (idx > maxIndex) maxIndex = idx;
			}

			HaulingPointRenamePatch.SetLocalName(userNamed, $"{BaseName} #{maxIndex + 1}");
		}

		private static int ExtractIndex(string name)
		{
			if (string.IsNullOrEmpty(name)) return 0;
			if (!name.StartsWith(BaseName)) return 0;

			string suffix = name.Substring(BaseName.Length).Trim();
			if (suffix.StartsWith("#")) suffix = suffix.Substring(1).Trim();

			if (int.TryParse(suffix, out int n)) return n;
			return 0;
		}		
        // internal, not private: Dev/DevHarness.cs presses the same user-menu
        // buttons a player clicks, so scripted tests exercise the real handler.
        internal void OnChangeAllowManualPumpingStationFetching()
        {
            allowManualPumpingStationFetching = !allowManualPumpingStationFetching;

            RefreshForbiddenTags();
            filteredStorage.FilterChanged();
            NotifyNetworkDirty();
        }
        internal void OnChangeWillSpill()
        {
            willSpill = !willSpill;
            NotifyNetworkDirty();
        }
        internal void ToggleWillSelfDestruct()
        {
            willSelfDestruct = !willSelfDestruct;
            NotifyNetworkDirty();
        }

        protected override void OnCleanUp()
        {
            filteredStorage.CleanUp();
        }

        // ---- multiplayer sync -------------------------------------------------

        private HaulingPointNet.PendingState pendingState;

        /// <summary>
        /// Marks the settings as changed and lets <see cref="Update"/> coalesce the
        /// burst of SetSliderValue calls produced while a slider is dragged into a
        /// single packet.
        /// </summary>
        internal void NotifyNetworkDirty() => pendingState.Capture(this);

        private void Update() => pendingState.Flush(this);

        internal void WriteNetworkState(HaulingPointStatePacket packet)
        {
            packet.Capacity = userMaxCapacity;
            packet.SelfDestruct = willSelfDestruct;
            packet.Spill = willSpill;
            packet.AllowBottle = allowManualPumpingStationFetching;
        }

        /// <summary>Read access for the dev harness; the field is serialized and private.</summary>
        internal bool WillSelfDestruct => willSelfDestruct;

        internal void ApplyNetworkState(float capacity, bool selfDestruct, bool spill, bool allowBottle)
        {
            capacity = ClampCapacity(capacity);
            if (userMaxCapacity == capacity && storage.capacityKg == capacity && willSelfDestruct == selfDestruct
                && willSpill == spill && allowManualPumpingStationFetching == allowBottle) return;

            ApplySettings(capacity, selfDestruct, spill, allowBottle);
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
            GameObject gameObject = (GameObject)data;
            if (!(gameObject == null))
            {
                HaulingPoint component = gameObject.GetComponent<HaulingPoint>();
                if (!(component == null))
                {
                    //this is copying settings TO the local variables from clipboard component
                    ApplySettings(component.userMaxCapacity, component.willSelfDestruct,
                        component.willSpill, component.allowManualPumpingStationFetching);
                    NotifyNetworkDirty();

                }
            }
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
				// Deliberately not sent to the network: Blueprints may run this on several peers,
				// before stacked markers have matching names, so a cell + name packet could
				// overwrite the wrong marker. See README, Known limitations.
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

    public class DeconstructableHaulingPoint : Workable
    {

        //modified deconstructable to replace default behavior, this one will deconstruct instantly when given decon order
        //however it won't drop any resources from the building itself, important because it's made of vacuum and this gives an error
        //also drops gas resource in canister form

        private static readonly EventSystem.IntraObjectHandler<DeconstructableHaulingPoint> OnRefreshUserMenuDelegate = new EventSystem.IntraObjectHandler<DeconstructableHaulingPoint>(delegate (DeconstructableHaulingPoint component, object data)
        {
            component.OnRefreshUserMenu(data);
        });
        private static readonly EventSystem.IntraObjectHandler<DeconstructableHaulingPoint> OnDeconstructDelegate = new EventSystem.IntraObjectHandler<DeconstructableHaulingPoint>(delegate (DeconstructableHaulingPoint component, object data)
        {
            component.OnDeconstruct();
        });
        private CellOffset[] placementOffsets
        {
            get
            {
                Building component = GetComponent<Building>();
                if (component != null)
                {
                    return component.Def.PlacementOffsets;
                }

                Debug.Assert(condition: false, "There's some error with MoveThisHere mod that the developer doesn't understand", this);
                return null;

            }
        }

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            Subscribe(493375141, OnRefreshUserMenuDelegate);
            Subscribe(-111137758, OnRefreshUserMenuDelegate);
            Subscribe(-790448070, OnDeconstructDelegate);

            CellOffset[][] table = OffsetGroups.InvertedStandardTable;
            CellOffset[] filter = null;
            CellOffset[][] offsetTable = OffsetGroups.BuildReachabilityTable(placementOffsets, table, filter);
            SetOffsetTable(offsetTable);
            //I really don't know what this celloffset stuff is about, too afraid to delete
            //from original deconstructable class


        }
        protected override void OnSpawn()
        {
            base.OnSpawn();

        }
        public void OnDeconstruct()
        {
            // Multiplayer: the host is authoritative for world changes, because
            // deleting the building also spawns the dropped items.
            switch (MP.Role)
            {
                case SessionRole.Host:
                    HostDeconstructAndBroadcast();
                    break;
                case SessionRole.Client:
                    // Ask the host; the local copy disappears when the host's
                    // broadcast comes back. This keeps item drops single-sourced.
                    HaulingPointNet.RequestDespawn(GetComponent<HaulingPoint>());
                    break;
                default:
                    LocalDeconstruct(dropContents: true);
                    break;
            }
        }

        /// <summary>Host: perform the real removal (with item drop) and tell everyone.</summary>
        internal void HostDeconstructAndBroadcast()
        {
            int cell = Grid.PosToCell(base.gameObject);
            HaulingPoint haulingPoint = GetComponent<HaulingPoint>();
            string key = haulingPoint != null ? HaulingPointNet.NameOf(haulingPoint) : string.Empty;

            // ONI Together's cell + layer deconstruct cannot address one of two
            // stacked markers; UpstreamDeconstructPatch replaces it with cell + name
            // on both ends, so this packet is the authoritative removal.
            var before = ItemSync.CaptureCell != null ? ItemSync.CaptureCell(cell) : null;
            LocalDeconstruct(dropContents: true);

            // DropAll has put the real items on the cell; send only what it added or
            // grew, so clients adopt the host's NetIds instead of their local copy
            // (which may have been numbered for a different cell).
            var after = ItemSync.CaptureCell != null ? ItemSync.CaptureCell(cell) : null;
            var dropped = ItemDropSync.Diff(before, after);
            HaulingPointNet.BroadcastDespawn(cell, key, dropped);
        }

        /// <summary>Client: the host already removed it, so just drop our copy.</summary>
        internal void RemoteDelete()
        {
            LocalDeconstruct(dropContents: false);
        }

        private void LocalDeconstruct(bool dropContents)
        {
            if (dropContents)
            {
                Storage storage = GetComponent<Storage>();
                HaulingPoint haulingPoint = GetComponent<HaulingPoint>();
                bool spill = haulingPoint != null && haulingPoint.willSpill;
                if (storage != null) storage.DropAll(spill, spill); //drop liquids and gasses based on setting
            }

            base.gameObject.DeleteObject(); //goodbye
        }


        private void OnRefreshUserMenu(object data)
        {
            if (!this.HasTag(GameTags.Stored))
            {
                KIconButtonMenu.ButtonInfo button = new KIconButtonMenu.ButtonInfo(
                    "action_deconstruct",
                    STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.REMOVE,
                    OnDeconstruct,
                    Action.NumActions,
                    null, null, null,
                    STRINGS.BUILDINGS.BUTTONS.HAULINGPOINT.REMOVE_TOOLTIP);
                Game.Instance.userMenu.AddButton(base.gameObject, button, 0f);
                //add deconstruct button
                //I thought about using cancel tool instead, but since it is made through build menu I thought this would be more intuivitive
            }
        }



    }


    public class FilteredStorageHaulingPoint
    {
        //this class is basically a copy of filteredstorage with just a few changes necessary to make hauling points work properly
        //for example, handling of forbidden tags for the auto bottler

        public static readonly HashedString FULL_PORT_ID = "FULL";

        private KMonoBehaviour root;

        private FetchList2 fetchList;

        private IUserControlledCapacity capacityControl;

        private TreeFilterable filterable;

        private Storage storage;

        private MeterController meter;

        private MeterController logicMeter;

        //private Tag[] requiredTags;

        private Tag[] forbiddenTags;

        private bool hasMeter = true;

        private bool useLogicMeter;

        private ChoreType choreType;

        public void SetHasMeter(bool has_meter)
        {
            hasMeter = has_meter;
        }

        public FilteredStorageHaulingPoint(KMonoBehaviour root, Tag[] forbidden_tags, IUserControlledCapacity capacity_control, bool use_logic_meter, ChoreType fetch_chore_type)
        {
            this.root = root;
            forbiddenTags = forbidden_tags;
            capacityControl = capacity_control;
            useLogicMeter = use_logic_meter;
            choreType = fetch_chore_type;
            root.Subscribe(-1697596308, OnStorageChanged);
            root.Subscribe(-543130682, OnUserSettingsChanged);
            filterable = root.FindOrAdd<TreeFilterable>();
            TreeFilterable treeFilterable = filterable;
            treeFilterable.OnFilterChanged = (Action<HashSet<Tag>>)Delegate.Combine(treeFilterable.OnFilterChanged, new Action<HashSet<Tag>>(OnFilterChanged));
            storage = root.GetComponent<Storage>();
            storage.Subscribe(644822890, OnOnlyFetchMarkedItemsSettingChanged);
            storage.Subscribe(-1852328367, OnFunctionalChanged);
        }

        private void OnOnlyFetchMarkedItemsSettingChanged(object data)
        {
            OnFilterChanged(filterable.GetTags());
        }

        private void CreateMeter()
        {
            if (hasMeter)
            {
                meter = new MeterController(root.GetComponent<KBatchedAnimController>(), "meter_target", "meter", Meter.Offset.Infront, Grid.SceneLayer.NoLayer, "meter_frame", "meter_level");
            }
        }

        private void CreateLogicMeter()
        {
            if (hasMeter)
            {
                logicMeter = new MeterController(root.GetComponent<KBatchedAnimController>(), "logicmeter_target", "logicmeter", Meter.Offset.Infront, Grid.SceneLayer.NoLayer);
            }
        }

        public void CleanUp()
        {
            if (filterable != null)
            {
                TreeFilterable treeFilterable = filterable;
                treeFilterable.OnFilterChanged = (Action<HashSet<Tag>>)Delegate.Remove(treeFilterable.OnFilterChanged, new Action<HashSet<Tag>>(OnFilterChanged));
            }
            if (fetchList != null)
            {
                fetchList.Cancel("Parent destroyed");
            }
        }

        public void FilterChanged()
        {
            if (hasMeter)
            {
                if (meter == null)
                {
                    CreateMeter();
                }
                if (logicMeter == null && useLogicMeter)
                {
                    CreateLogicMeter();
                }
            }
            OnFilterChanged(filterable.GetTags());
            UpdateMeter();
        }

        private void OnUserSettingsChanged(object data)
        {
            OnFilterChanged(filterable.GetTags());
            UpdateMeter();
        }

        private void OnStorageChanged(object data)
        {
            if (fetchList == null)
            {
                OnFilterChanged(filterable.GetTags());
            }
            UpdateMeter();
        }

        private void OnFunctionalChanged(object data)
        {
            OnFilterChanged(filterable.GetTags());
        }

        private void UpdateMeter()
        {
            float maxCapacityMinusStorageMargin = GetMaxCapacityMinusStorageMargin();
            float positionPercent = Mathf.Clamp01(GetAmountStored() / maxCapacityMinusStorageMargin);
            if (meter != null)
            {
                meter.SetPositionPercent(positionPercent);
            }
        }

        public bool IsFull()
        {
            float maxCapacityMinusStorageMargin = GetMaxCapacityMinusStorageMargin();
            float num = Mathf.Clamp01(GetAmountStored() / maxCapacityMinusStorageMargin);
            if (meter != null)
            {
                meter.SetPositionPercent(num);
            }
            if (!(num >= 1f))
            {
                return false;
            }
            return true;
        }

        private void OnFetchComplete()
        {
            OnFilterChanged(filterable.GetTags());
        }

        private float GetMaxCapacity()
        {
            float num = storage.capacityKg;
            if (capacityControl != null)
            {
                num = Mathf.Min(num, capacityControl.UserMaxCapacity);
            }
            return num;
        }

        private float GetMaxCapacityMinusStorageMargin()
        {
            return GetMaxCapacity() - storage.storageFullMargin;
        }

        private float GetAmountStored()
        {
            float result = storage.MassStored();
            if (capacityControl != null)
            {
                result = capacityControl.AmountStored;
            }
            return result;
        }

        private bool IsFunctional()
        {
            Operational component = storage.GetComponent<Operational>();
            if (!(component == null))
            {
                return component.IsFunctional;
            }
            return true;
        }

        public void SetForbiddenTags(Tag[] forbidden_tags)
        {
            forbiddenTags = forbidden_tags; //wouldn't need this whole class except for that
                                            //and actually, after the update 10/4 which added new public methods to modify forbidden tags, may well be entirely unnecessary
                                            //but... if it ain't broke, I'm not fixing it
        }

        private void OnFilterChanged(HashSet<Tag> tags)
        {
            bool flag = tags != null && tags.Count != 0;
            if (fetchList != null)
            {
                fetchList.Cancel("");
                fetchList = null;
            }
            float maxCapacityMinusStorageMargin = GetMaxCapacityMinusStorageMargin();
            float amountStored = GetAmountStored();
            float num = Mathf.Max(0f, maxCapacityMinusStorageMargin - amountStored);
            if (num > 0f && flag && IsFunctional())
            {
                num = Mathf.Max(0f, GetMaxCapacity() - amountStored);
                fetchList = new FetchList2(storage, choreType);
                fetchList.ShowStatusItem = false;
                fetchList.Add(tags, forbiddenTags, num, Operational.State.Functional);
                fetchList.Submit(OnFetchComplete, check_storage_contents: false);
            }
        }

        public void SetLogicMeter(bool on)
        {
            if (logicMeter != null)
            {
                logicMeter.SetPositionPercent(on ? 1f : 0f);
            }
        }
        /*public void AddForbiddenTag(Tag forbidden_tag)
		{
			if (forbiddenTags == null)
			{
				forbiddenTags = new Tag[0];
			}
			if (!forbiddenTags.Contains(forbidden_tag))
			{
				forbiddenTags = forbiddenTags.Append(forbidden_tag);
				OnFilterChanged(filterable.GetTags());
			}
		}

		public void RemoveForbiddenTag(Tag forbidden_tag)
		{
			if (forbiddenTags != null)
			{
				List<Tag> list = new List<Tag>(forbiddenTags);
				list.Remove(forbidden_tag);
				forbiddenTags = list.ToArray();
				OnFilterChanged(filterable.GetTags());
			}
		}*/
    }


}
