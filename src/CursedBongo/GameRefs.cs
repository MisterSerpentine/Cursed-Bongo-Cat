using System.Reflection;
using BongoCat;
using BongoCat.Multiplayer;
using DG.Tweening;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Vfx;

namespace CursedBongo
{
    /// <summary>Resolved handles to the game's own objects. Any of them may be null if the game changed.</summary>
    public class GameRefs
    {
        public Cat Cat;
        public Transform CatRoot;
        public Transform RotTransform;
        public EmoteSpawner Emotes;
        public CatPatter Patter;
        public CatSpeech Speech;
        public Image BodyImage;
        public Image RightPawImage;
        public CatBobbing Bobbing;
        public Sprite HeartSprite;

        private TMP_Text _speechText;
        public TMP_Text SpeechText => _speechText;
        private MethodInfo _showSpeech;
        private static readonly FieldInfo BobSequenceField = AccessTools.Field(typeof(CatBobbing), "_sequence");

        public bool Resolved { get; private set; }

        private static readonly FieldInfo DraggableField = AccessTools.Field(typeof(MainCat), "_draggable");
        private static readonly FieldInfo MenuField = AccessTools.Field(typeof(MainCat), "_menu");

        /// <summary>The game's drag frame for the main cat: its resting spot. Null until the game has built it.</summary>
        public static Transform Frame
        {
            get
            {
                var mc = MainCat.Instance;
                var d = mc && DraggableField != null ? DraggableField.GetValue(mc) as Component : null;
                return d ? d.transform : null;
            }
        }

        /// <summary>True while the cat's own menu (shop, settings, ...) is open.</summary>
        public static bool MenuOpen
        {
            get
            {
                var mc = MainCat.Instance;
                var m = mc && MenuField != null ? MenuField.GetValue(mc) as Component : null;
                return m && m.gameObject.activeInHierarchy;
            }
        }

        public bool TryResolve()
        {
            if (Resolved) return true;
            if (!Cat.Instance || !CatInventory.Instance || !CatInventory.Instance.IsInitialized) return false;

            Cat = Cat.Instance;
            CatRoot = Cat.transform;
            RotTransform = Cat.catRotator ? Cat.catRotator.CatTransform : null;
            Emotes = Cat.emoteSpawner;
            Patter = Cat.catPatter;
            Bobbing = Cat.catBobbing;
            BodyImage = Get<Image>(Cat, "_bodyImage");
            RightPawImage = Get<Image>(Cat, "_rightPawImage");
            HeartSprite = Patter ? Get<Sprite>(Patter, "_heartIcon") : null;

            foreach (var s in Object.FindObjectsByType<CatSpeech>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (Get<Object>(s, "_speechButton", quiet: true) != null) { Speech = s; break; }
            }
            if (Speech)
            {
                _speechText = Get<TMP_Text>(Speech, "_speechText");
                _showSpeech = AccessTools.Method(typeof(CatSpeech), "ShowSpeech");
            }
            else Plugin.Log.LogWarning("CursedBongo: missing main CatSpeech");

            Resolved = true;
            Plugin.Log.LogInfo($"refs ok: speech={Speech != null} bob={BobSequence != null} heart={HeartSprite != null} rot={RotTransform != null}");
            return true;
        }

        public Sequence BobSequence => Bobbing ? BobSequenceField?.GetValue(Bobbing) as Sequence : null;

        /// <summary>Shows a speech bubble over the main cat on this screen only.</summary>
        public void Say(string text)
        {
            if (_speechText == null || _showSpeech == null) return;
            _speechText.text = text;
            _showSpeech.Invoke(Speech, null);
        }

        private static T Get<T>(object owner, string field, bool quiet = false) where T : class
        {
            var f = AccessTools.Field(owner.GetType(), field);
            var v = f?.GetValue(owner) as T;
            if (v == null && !quiet) Plugin.Log.LogWarning($"CursedBongo: missing {owner.GetType().Name}.{field}");
            return v;
        }
    }
}
