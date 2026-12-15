using System;
using System.Collections.Generic;
using System.Drawing;

// The game opens a worn item's tooltip anywhere inside the slot's square,
// which is a few pixels larger on every side than the icon boxes used for
// fingerprints. Decide which slot the pointer is on from these squares only.
// Fingerprints keep their own boxes, so saved icons never move.
sealed partial class Inventory {
    // Left, top, right and bottom in the same 973-high units as the icon boxes.
    // Measured from the game's hover fill at 2560 x 1372 (belt from its frame),
    // then grown 10 units (14 px there) on each side: the game keeps a card
    // with the pointer on the slot's frame border and just past it (amulet
    // to x 2309 and y 348 in the owner's clips). Where two grown squares
    // would meet, the gap between their fills is split halfway, so squares
    // never overlap. Bow and quiver tops stay at the fill: the weapon set
    // tabs sit just above them.
    static readonly Dictionary<string,double[]> hover=new Dictionary<string,double[]>{
        {"bows",new[]{58.1,110.6,171.7,306.4}},{"quivers",new[]{429.7,110.6,543.3,306.4}},
        {"helmets",new[]{243.9,90.7,357.5,199.3}},{"body armours",new[]{243.9,199.3,357.5,353.1}},
        {"amulets",new[]{360.2,184.3,427.0,247.5}},{"belts",new[]{243.9,353.1,357.5,415.7}},
        {"gloves",new[]{127.6,306.4,241.2,415.7}},{"boots",new[]{360.2,306.4,473.8,415.7}},
        {"rings",new[]{174.4,243.9,241.2,306.4}},{"rings2",new[]{360.2,247.5,427.0,306.4}}
    };
    static Rectangle Hover(Size frame,string slot){
        var r=hover[slot];
        double unit=frame.Height/973.0;
        return Rectangle.FromLTRB(frame.Width-(int)Math.Round((600-r[0])*unit),(int)Math.Round(r[1]*unit),
            frame.Width-(int)Math.Round((600-r[2])*unit),(int)Math.Round(r[3]*unit));
    }
}
