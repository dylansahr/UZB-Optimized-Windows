
#pragma once

#ifdef _WIN32

class RawMouse
{
public:
	RawMouse(void* ownerWindow);
	~RawMouse();

	float GetX();
	float GetY();

private:
	LRESULT OnMessage(INT message, WPARAM wparam, LPARAM lparam);
	static LRESULT CALLBACK WindowProc(HWND hWnd, UINT msg, WPARAM wParam, LPARAM lParam);

	HWND handle = 0;
	int x = 0;
	int y = 0;
	bool haveAbs = false;
	long lastAbsX = 0;
	long lastAbsY = 0;

	friend class RawMouseWindowClass;
};

#else

class RawMouse
{
public:
	RawMouse(void* ownerWindow);
	~RawMouse();

	float GetX();
	float GetY();
};

#endif
