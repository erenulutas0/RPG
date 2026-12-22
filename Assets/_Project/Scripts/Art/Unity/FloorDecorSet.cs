using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cryptforge.Art
{
    // A floor's decor (FloorDecor): its one page of pictures and where each stands; on an enclosed floor also the plate far
    // behind its walls and the objects of HallProps whose pictures it brings itself. Written by
    // Tools/ArtReview/PackFloorDecor.py into Resources/Decor/<key>, so a floor's page is loaded only for that floor.
    public sealed class FloorDecorSet : ScriptableObject
    {
        public const string Folder = "Decor/";

        [SerializeField] private Texture2D _page;
        [SerializeField] private Texture2D _far;
        // The far plate's centre on the map and its size, drawn units; and how much of the camera's way it goes along
        // (0 nailed to the map, 1 to the screen).
        [SerializeField] private Vector4 _farBox;
        [SerializeField] private float _farFollow;
        // What shows past the far plate's edge.
        [SerializeField] private Color32 _ink = new Color32(15, 14, 22, 255);
        [SerializeField] private string[] _replaces = Array.Empty<string>();
        [SerializeField] private FloorDecorPiece[] _pieces = Array.Empty<FloorDecorPiece>();

        public Texture2D Page => _page;
        public Texture2D Far => _far;
        public Vector4 FarBox => _farBox;
        public float FarFollow => _farFollow;
        public Color32 Ink => _ink;
        public IReadOnlyList<FloorDecorPiece> Pieces => _pieces;
        public bool IsValid => _page != null && _pieces != null && _pieces.Length > 0;

        // Whether the decor brings the picture of this object of the floor (HallProps' name).
        public bool Replaces(string prop) => _replaces != null && Array.IndexOf(_replaces, prop) >= 0;

        // The standing piece on an object's footprint, or -1.
        public int StandingAt(float x, float y)
        {
            for (int i = 0; _pieces != null && i < _pieces.Length; i++)
                if (_pieces[i].Layer == FloorDecorLayer.Standing && Mathf.Abs(_pieces[i].X - x) < .6f && Mathf.Abs(_pieces[i].Y - y) < .6f)
                    return i;
            return -1;
        }

        // A piece's picture as a sprite of the page, its pivot the point it stands at; the caller owns it. A mirrored piece's
        // picture is the page's own: draw it with flipX.
        public Sprite SpriteOf(int index)
        {
            FloorDecorPiece piece = _pieces[index];
            bool mirrored = piece.U0 > piece.U1;
            float west = Mathf.Min(piece.U0, piece.U1) * _page.width, east = Mathf.Max(piece.U0, piece.U1) * _page.width;
            float south = piece.V0 * _page.height, north = piece.V1 * _page.height;
            float across = mirrored ? (piece.Left + piece.Width) / piece.Width : -piece.Left / piece.Width;
            return Sprite.Create(_page, new Rect(west, south, east - west, north - south), new Vector2(across, -piece.Bottom / piece.Height),
                (east - west) / piece.Width, 0, SpriteMeshType.FullRect);
        }

        public bool IsMirrored(int index) => _pieces[index].U0 > _pieces[index].U1;
    }
}
