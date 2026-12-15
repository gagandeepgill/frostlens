using System;
using System.Collections.Generic;
using System.Drawing;

// The game opens a worn item's tooltip anywhere inside the slot's square,
// which is a few pixels larger on every side than the icon boxes used for
// fingerprints. Decide which slot the pointer is on from these squares only.
// Fingerprints keep their own boxes, so saved icons never move.
sealed partial class Inventory {
    // Left, top, right and bottom in the same 973-high units as the icon boxes.
    // Measured from the game's hover fill at 2560 x 1372 (belt from its frame).
    static readonly Dictionary<string,double[]> hover=new Dictionary<string,double[]>{
        {"bows",new[]{68.1,110.6,161.7,300.7}},{"quivers",new[]{439.7,110.6,533.3,300.7}},
        {"helmets",new[]{253.9,100.7,347.5,192.9}},{"body armours",new[]{253.9,205.7,347.5,347.5}},
        {"amulets",new[]{370.2,194.3,417.0,241.1}},{"belts",new[]{253.9,358.8,347.5,405.7}},
        {"gloves",new[]{137.6,312.0,231.2,405.7}},{"boots",new[]{370.2,312.0,463.8,405.7}},
        {"rings",new[]{184.4,253.9,231.2,300.7}},{"rings2",new[]{370.2,253.9,417.0,300.7}}
    };
    static Rectangle Hover(Size frame,string slot){
        var r=hover[slot];
        double unit=frame.Height/973.0;
        return Rectangle.FromLTRB(frame.Width-(int)Math.Round((600-r[0])*unit),(int)Math.Round(r[1]*unit),
            frame.Width-(int)Math.Round((600-r[2])*unit),(int)Math.Round(r[3]*unit));
    }
}
