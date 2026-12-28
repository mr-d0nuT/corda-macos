using System;
using System.Collections.Generic;

namespace CordaWin
{
    /// <summary>Qué cuelga y en qué orden. No sabe nada de ventanas ni de animaciones.</summary>
    internal sealed class Clothesline
    {
        /// <summary>Cuántas imágenes se quedan enteras en memoria.</summary>
        public const int WholePictures = 12;
        private const int UndoLimit = 30;

        private readonly List<Garment> _garments = new List<Garment>();   // de izquierda a derecha en cada lado del nudo
        private readonly List<Action> _undo = new List<Action>();
        private int _turn;

        public event Action Changed;

        /// <summary>La última en llegar, esté donde esté.</summary>
        public Garment Newest
        {
            get
            {
                Garment newest = null;
                foreach (Garment g in _garments) if (newest == null || g.Turn > newest.Turn) newest = g;
                return newest;
            }
        }
        public List<Garment> Loose => _garments.FindAll(g => !g.Pinned);
        public List<Garment> Pinned => _garments.FindAll(g => g.Pinned);

        /// <summary>De izquierda a derecha: primero lo fijado y después lo demás.</summary>
        public List<Garment> InOrder(string query)
        {
            List<Garment> order = _garments.FindAll(g => g.Pinned && g.Matches(query));
            order.AddRange(_garments.FindAll(g => !g.Pinned && g.Matches(query)));
            return order;
        }

        public Garment FindPicture(string fingerprint)
        {
            return string.IsNullOrEmpty(fingerprint) ? null : _garments.Find(g => g.Fingerprint == fingerprint);
        }

        /// <summary>Las imágenes que llegaron hace tiempo dejan de ocupar memoria.</summary>
        private void Lighten()
        {
            List<Garment> pictures = _garments.FindAll(g => g.IsWhole);
            pictures.Sort((a, b) => b.Turn.CompareTo(a.Turn));
            for (int i = WholePictures; i < pictures.Count; i++) pictures[i].Lighten();
        }

        /// <summary>Cuelga una prenda entre dos vecinas o, si no se indican, la primera de las sueltas.</summary>
        public void Hang(Garment garment, Garment left = null, Garment right = null)
        {
            garment.Turn = ++_turn;
            _garments.Insert(0, garment);
            if (left != null || right != null) Position(garment, left, right);
            Lighten();
            Changed?.Invoke();
        }

        /// <summary>A la izquierda del nudo todo está fijado, y a la derecha nada. Junto al nudo, se queda como estaba.</summary>
        public static bool PinnedBetween(Garment left, Garment garment, Garment right)
        {
            if (right != null && right.Pinned) return true;
            if (left != null && !left.Pinned) return false;
            return garment.Pinned;
        }

        private void Position(Garment garment, Garment left, Garment right)
        {
            _garments.Remove(garment);
            garment.Pinned = PinnedBetween(left, garment, right);
            int at = right != null && right.Pinned == garment.Pinned ? _garments.IndexOf(right) : -1;
            if (at < 0 && left != null && left.Pinned == garment.Pinned && _garments.Contains(left)) at = _garments.IndexOf(left) + 1;
            _garments.Insert(Math.Max(0, at), garment);
        }

        /// <summary>Cambia de sitio una prenda. Devuelve false si se queda donde estaba.</summary>
        public bool Place(Garment garment, Garment left, Garment right)
        {
            if (left == garment || right == garment || !_garments.Contains(garment)) return false;
            List<Garment> before = new List<Garment>(_garments);
            string order = string.Join(" ", InOrder("").ConvertAll(g => g.Id));
            bool pinned = garment.Pinned;
            Position(garment, left, right);
            if (pinned == garment.Pinned && order == string.Join(" ", InOrder("").ConvertAll(g => g.Id))) return false;
            Remember(() =>
            {
                if (!_garments.Remove(garment)) return;
                garment.Pinned = pinned;
                PutBack(garment, before);
            });
            Changed?.Invoke();
            return true;
        }

        /// <summary>Delante de la vecina más cercana de entonces que siga colgada.</summary>
        private void PutBack(Garment garment, List<Garment> before)
        {
            int at = _garments.Count;
            for (int next = before.IndexOf(garment) + 1; next < before.Count; next++)
            {
                int index = _garments.IndexOf(before[next]);
                if (index >= 0) { at = index; break; }
            }
            _garments.Insert(at, garment);
        }

        public void Restore(IEnumerable<Garment> garments)
        {
            _garments.AddRange(garments);
            List<Garment> arrival = new List<Garment>(_garments);
            arrival.Sort((a, b) => a.HungAt.CompareTo(b.HungAt));
            foreach (Garment g in arrival) g.Turn = ++_turn;
            Lighten();
            Changed?.Invoke();
        }

        /// <summary>Descuelga varias a la vez; un solo deshacer las devuelve todas a su sitio.</summary>
        public bool TakeDown(ICollection<Garment> garments)
        {
            List<Garment> before = new List<Garment>(_garments);
            if (_garments.RemoveAll(garments.Contains) == 0) return false;
            Remember(() =>
            {
                foreach (Garment g in garments)
                {
                    if (before.Contains(g) && !_garments.Contains(g)) PutBack(g, before);
                }
            });
            Changed?.Invoke();
            return true;
        }

        public void TogglePin(Garment garment)
        {
            garment.Pinned = !garment.Pinned;
            Remember(() => garment.Pinned = !garment.Pinned);
            Changed?.Invoke();
        }

        /// <summary>El contenido de una prenda ha cambiado sin moverse de sitio.</summary>
        public void NotifyEdited() => Changed?.Invoke();

        public bool Undo()
        {
            if (_undo.Count == 0) return false;
            Action last = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            last();
            Changed?.Invoke();
            return true;
        }

        private void Remember(Action revert)
        {
            _undo.Add(revert);
            if (_undo.Count > UndoLimit) _undo.RemoveAt(0);
        }
    }
}
