from figures import *
from draw import *
from math import hypot

def held():
    series('bounded','How four ships carry their captain',
        'The gold ship has no engine. The orange pilots get its position and velocity by radio. Their dock is the dashed circle.',
        [('bring-bounded-watch-0-1706.json','Curve around the stranded ship, then push',[1.6,4.0,6.58]),
         ('bring-offset-watch-0-1706.json','Control   /   aim just behind the same hull',[1.6,4.0,6.58])],
        (-14,60,-25,20),'haul','No pilot has an assigned side. Two share the push. The other two have to turn before they can join in.',
        'Petri seed 1706. Delivery at 6.58 s. In the second run the crew misses the five-unit dock by at least 7.4 units over 20 seconds.',7,262)

def save1839():
    t=plottable('fight-bounded-shove-0-1839.json')
    setup(1380,1164)
    label(32,20,'They missed their dock by 0.20 units',34,white,True)
    label(32,74,'Blue wants the gold hull intact. Both sides use engine thrust and contact. The pilot never shoots or dashes.',19,data)
    for j,(T,txt,sub) in enumerate([
        (10.5,'The pilot digs in','Three noses are pushing.'),
        (12.0,'The whole group slips past','The hull clears the orange dock.'),
        (13.5,'The crew turns to correct','Blue is already on the other side.')]):
        x=32+j*442
        label(x,120,txt,21,prize,True)
        label(x,153,sub,17,data)
        points(t,(18,65,-10,20),x,190,430,314,T,1.5,'close')
    label(32,530,'The pilot takes it all the way back in 5.94 seconds',25,white,True)
    points(t,(-60,69,-12,33),32,581,1314,453,19.44,5.94,'return')
    label(32,1054,'At 13.50 seconds the gold ship is 5.20 units from the center of the five-unit dock. All four defenders are still alive.',19,data)
    label(32,1099,'Petri seed 1839. Upper panels use the same close-up. The last panel shows both docks. The pilot takes 105.7 damage and survives.',16,'#94A7BA')
    save('near-miss.png')
held()
save1839()

series('grip','The same pilot with two contact surfaces',
    'Gold is the disabled ship. The dashed rim touches both teams. Blue uses digital steering with 200 ms of delay and 5 degrees of aim noise.',
    [('rubber-bounded-brush-0-3030.json','Friction 0.25   /   the pilot keeps contact and steers the hull clear',[3,6.5,16.6]),
     ('smooth-bounded-brush-0-3030.json','Friction 0   /   the same controls let the hull slide past',[3,5.6,6.54])],
    (-61,76,-38,24),'rim','Both contact rims have a radius of three units. The steering rule and its input errors are identical. The last panel shows each delivery.',
    'Petri seed 3030. The pilot aims at the hull and projects relative motion 0.25 seconds ahead to steer. The whole trip took 16.6 seconds with grip.',11,259)

def forked():
    setup(1320,745)
    label(32,18,'What if the pilot lets go?',34,white,True)
    label(33,70,'Same starting positions. Same flight for 13 seconds. The only change is whether the pilot keeps pushing.',18,data)
    for i,(src,end,title,caption) in enumerate([
        ('fight-bounded-shove-0-1839.json',13.50,'Hold pressure','The center clears the docking radius by 0.20 u.'),
        ('release-bounded-shove-0-1839.json',13.72,'Release the controls','Bastion takes the captain home 0.72 s later.')]):
        t=plottable(src)
        x=33+634*i
        label(x,119,title,25,prize if not i else data,True)
        points(t,(35,65,-6.5,14.5),x,175,620,442,end,1.5,'close')
        label(x,638,caption,19,white)
    label(33,696,'Petri seed 1839. The dock tests the ship center. Blue recovers the hull at 19.44 s if it keeps pushing. No pilot shots or dash.',17,data)
    save('release.png')
forked()

