using UnityEngine;

namespace Abysses.Network
{
    /// <summary>
    /// Empreinte du build (générée par l'éditeur, voir AbyssesNetworkVersion) : deux machines ne se connectent que si elle est
    /// identique. Elle voyage dans l'annonce réseau local et dans les propriétés de la session en ligne.
    /// </summary>
    public static class NetworkVersion
    {
        static string value;

        public static string Value
        {
            get
            {
                if (value != null) return value;
                var asset = Resources.Load<TextAsset>("AbyssesNetworkVersion");
                value = asset != null ? asset.text.Trim() : string.Empty;
                if (string.IsNullOrEmpty(value)) value = "v" + Application.version;
                return value;
            }
        }
    }
}
