import numpy as np
SC=dict(a=1.6547/.9133,b=1.6547/.9099)
CX=dict(a=-.0043,b=-.0008)
# 원본 관절 (블렌더 좌표 x 왼쪽몸이 +, y 뒤가 +, z 위; 키 1). x는 한쪽만 적는다
R=dict(a=dict(upper=(.117,.030,.765),fore=(.196,.022,.648),hand=(.266,-.046,.540),tip=(.290,-.075,.480),thigh=(.050,.015,.497),shin=(.083,.012,.277),foot=(.100,.035,.05),toe=(.112,-.03,.02)),
       b=dict(upper=(.115,.030,.765),fore=(.189,.030,.640),hand=(.254,-.038,.528),tip=(.272,-.066,.470),thigh=(.050,.010,.495),shin=(.080,.008,.277),foot=(.108,.030,.05),toe=(.122,-.035,.02)))
MID=dict(a=dict(hips=(.010,.508),spine=(.010,.583),chest=(.012,.675),neck=(.016,.812),head=(.012,.846),top=(.012,.98)),b=dict(hips=(.006,.506),spine=(.006,.58),chest=(.008,.672),neck=(.012,.81),head=(.010,.842),top=(.010,.98)))
def joints(k):
    """미터, x 오른쪽, y 위, z 앞"""
    s=SC[k]; J={n:np.array([0,z,-y])*s for n,(y,z) in MID[k].items()}
    for n,(x,y,z) in R[k].items():
        for S,g in (('R',1),('L',-1)): J[n+S]=np.array([g*x,z,-y])*s
    for S in 'RL': J['foot'+S][1]=.09
    return J
def toM(v,k): v=np.asarray(v,float); return np.stack([-(v[:,0]-CX[k]),v[:,2],-v[:,1]],1)*SC[k]
def fromM(p,k): p=np.asarray(p,float)/SC[k]; return np.stack([-p[:,0]+CX[k],-p[:,2],p[:,1]],1)
